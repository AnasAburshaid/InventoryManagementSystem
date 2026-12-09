using System.Net;
using System.Net.Http.Json;
using InventoryManagementSystem.Business.Authentication;
using InventoryManagementSystem.Business.Authentication.DTOs;
using InventoryManagementSystem.Business.Authentication.Services;
using InventoryManagementSystem.Business.DTOs.WarehouseAssignment;
using InventoryManagementSystem.Business.Users.DTOs;
using InventoryManagementSystem.Business.Users.Services;
using InventoryManagementSystem.Business.WarehouseAssignments;
using InventoryManagementSystem.Business.WarehouseAssignments.DTOs;
using InventoryManagementSystem.Business.WarehouseAssignments.Services;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Identity;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace InventoryManagementSystem.IntegrationTests;

public class DeploymentPreparationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public DeploymentPreparationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task EmptySqlServerDatabase_CanBeInitializedFromEfModels_AndExportIdempotentScript()
    {
        const string dbName = "InventoryManagementSystem_SchemaInitTestDb";
        const string masterConn = "Server=.;Database=master;Trusted_Connection=True;TrustServerCertificate=True;";
        const string testConn = $"Server=.;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;";

        await using (var master = new SqlConnection(masterConn))
        {
            await master.OpenAsync();
            await using var dropCmd = master.CreateCommand();
            dropCmd.CommandText = $@"
                IF DB_ID('{dbName}') IS NOT NULL
                BEGIN
                    ALTER DATABASE [{dbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{dbName}];
                END;
                CREATE DATABASE [{dbName}];";
            await dropCmd.ExecuteNonQueryAsync();
        }

        try
        {
            var identityOpts = new DbContextOptionsBuilder<ApplicationIdentityDbContext>()
                .UseSqlServer(testConn)
                .Options;
            var inventoryOpts = new DbContextOptionsBuilder<InventoryDbContext>()
                .UseSqlServer(testConn)
                .Options;

            await using var identityDb = new ApplicationIdentityDbContext(identityOpts);
            await using var inventoryDb = new InventoryDbContext(inventoryOpts);

            // 1. Apply Identity & Inventory migrations cleanly
            await identityDb.Database.MigrateAsync();
            await inventoryDb.Database.MigrateAsync();

            // 2. Verify generated InventoryDbContext DDL includes Phase 3/4 tables and indexes
            string inventoryDdl = inventoryDb.Database.GenerateCreateScript();
            Assert.Contains("CREATE TABLE [StockMovement]", inventoryDdl);
            Assert.Contains("CREATE TABLE [GoodsReceipt]", inventoryDdl);
            Assert.Contains("CREATE TABLE [GoodsReceiptLine]", inventoryDdl);
            Assert.Contains("UX_GoodsReceipt_PO_Reference", inventoryDdl);
            Assert.Contains("IX_AuditLog_CreatedAt", inventoryDdl);
            Assert.Contains("IX_StockMovement_WarehouseId_ProductId_Covering", inventoryDdl);

            await using (var conn = new SqlConnection(testConn))
            {
                await conn.OpenAsync();

                // 3. Verify all 33+ tables exist (7 Identity + __EFMigrationsHistory + 25 Inventory)
                await using var countCmd = conn.CreateCommand();
                countCmd.CommandText = "SELECT COUNT(*) FROM sys.tables;";
                int tableCount = Convert.ToInt32(await countCmd.ExecuteScalarAsync());
                Assert.True(tableCount >= 33, $"Expected at least 33 tables, found {tableCount}");

                // 4. Verify sp_getapplock works inside a transaction on the initialized DB
                await using var tx = conn.BeginTransaction();
                await using var lockCmd = conn.CreateCommand();
                lockCmd.Transaction = tx;
                lockCmd.CommandText = "DECLARE @r INT; EXEC @r = sp_getapplock @Resource='DeployCheck', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=5000; SELECT @r;";
                int lockResult = Convert.ToInt32(await lockCmd.ExecuteScalarAsync());
                Assert.True(lockResult >= 0, $"sp_getapplock failed with code {lockResult}");
                await tx.RollbackAsync();
            }

            // 5. Export combined idempotent SQL deployment script to Database/init_azure_sql_schema.sql
            string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
            string dbDir = Path.Combine(repoRoot, "Database");
            Directory.CreateDirectory(dbDir);

            string identityScript = identityDb.Database.GenerateCreateScript();
            string combined = "-- Auto-generated from ApplicationIdentityDbContext + InventoryDbContext EF Core models\n"
                + "-- One-time initialization script for an empty SQL Server / Azure SQL Database\n\n"
                + "SET ANSI_NULLS ON;\n"
                + "SET QUOTED_IDENTIFIER ON;\n"
                + "GO\n\n"
                + "-- ==========================================\n"
                + "-- 1. ASP.NET Core Identity Schema\n"
                + "-- ==========================================\n"
                + identityScript + "\nGO\n\n"
                + "-- ==========================================\n"
                + "-- 2. Inventory & Warehouse Domain Schema\n"
                + "-- ==========================================\n"
                + "SET ANSI_NULLS ON;\n"
                + "SET QUOTED_IDENTIFIER ON;\n"
                + "GO\n\n"
                + inventoryDdl + "\nGO\n";

            await File.WriteAllTextAsync(Path.Combine(dbDir, "init_azure_sql_schema.sql"), combined);
        }
        finally
        {
            await using var master = new SqlConnection(masterConn);
            await master.OpenAsync();
            await using var dropCmd = master.CreateCommand();
            dropCmd.CommandText = $@"
                IF DB_ID('{dbName}') IS NOT NULL
                BEGIN
                    ALTER DATABASE [{dbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{dbName}];
                END;";
            await dropCmd.ExecuteNonQueryAsync();
        }
    }

    [Fact]
    public async Task PrePhase3SeededSqlServerDatabase_UpgradesToGoodsReceiptMigrationWithoutDataLoss_OnRealSqlServer()
    {
        const string dbName = "InventoryManagementSystem_MigrationUpgradeTestDb";
        const string masterConn = "Server=.;Database=master;Trusted_Connection=True;TrustServerCertificate=True;";
        const string testConn = $"Server=.;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;";

        await using (var master = new SqlConnection(masterConn))
        {
            await master.OpenAsync();
            await using var dropCmd = master.CreateCommand();
            dropCmd.CommandText = $@"
                IF DB_ID('{dbName}') IS NOT NULL
                BEGIN
                    ALTER DATABASE [{dbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{dbName}];
                END;
                CREATE DATABASE [{dbName}];";
            await dropCmd.ExecuteNonQueryAsync();
        }

        try
        {
            var identityOpts = new DbContextOptionsBuilder<ApplicationIdentityDbContext>()
                .UseSqlServer(testConn)
                .Options;
            var inventoryOpts = new DbContextOptionsBuilder<InventoryDbContext>()
                .UseSqlServer(testConn)
                .Options;

            await using var identityDb = new ApplicationIdentityDbContext(identityOpts);
            await using var inventoryDb = new InventoryDbContext(inventoryOpts);

            await identityDb.Database.MigrateAsync();

            // 1. Initialize at the pre-Phase 3 baseline migration
            var migrator = inventoryDb.GetService<IMigrator>();
            await migrator.MigrateAsync("20261209160042_InitialInventoryBaseline");

            // 2. Seed pre-Phase 3 rows directly via SQL
            var catId = Guid.NewGuid();
            var uomId = Guid.NewGuid();
            var prodId = Guid.NewGuid();
            var whId = Guid.NewGuid();
            var supId = Guid.NewGuid();
            var poId = Guid.NewGuid();
            var polId = Guid.NewGuid();

            await using (var conn = new SqlConnection(testConn))
            {
                await conn.OpenAsync();
                await using var seedCmd = conn.CreateCommand();
                seedCmd.CommandText = @"
                    INSERT INTO [Category] ([Id], [Name], [IsActive], [CreatedAt]) VALUES (@catId, N'Hardware', 1, SYSUTCDATETIME());
                    INSERT INTO [UnitOfMeasure] ([Id], [Name], [Code], [IsActive], [CreatedAt]) VALUES (@uomId, N'Piece', 'PCS', 1, SYSUTCDATETIME());
                    INSERT INTO [Product] ([Id], [SKU], [Name], [CategoryId], [UnitOfMeasureId], [SellingPrice], [ReorderThreshold], [IsActive], [CreatedAt])
                    VALUES (@prodId, 'SKU-MIG-01', N'Industrial Valve', @catId, @uomId, 49.99, 5, 1, SYSUTCDATETIME());
                    INSERT INTO [Warehouse] ([Id], [Name], [Code], [IsActive], [CreatedAt]) VALUES (@whId, N'Main Hub', 'WH-MAIN', 1, SYSUTCDATETIME());
                    INSERT INTO [Supplier] ([Id], [Name], [IsActive], [CanSupplyAllCategories], [CanSupplyAllBrands], [CreatedAt])
                    VALUES (@supId, N'Acme Supply', 1, 1, 1, SYSUTCDATETIME());
                    INSERT INTO [PurchaseOrder] ([Id], [PurchaseOrderNumber], [SupplierId], [WarehouseId], [OrderDate], [Status], [CreatedByUserId], [CreatedAt])
                    VALUES (@poId, 'PO-MIG-0001', @supId, @whId, SYSUTCDATETIME(), 'Received', 'seed-user', SYSUTCDATETIME());
                    INSERT INTO [PurchaseOrderLine] ([Id], [PurchaseOrderId], [LineNumber], [ProductId], [QuantityOrdered], [QuantityReceived], [UnitCost])
                    VALUES (@polId, @poId, 1, @prodId, 10, 10, 24.50);
                    INSERT INTO [StockMovement] ([Id], [WarehouseId], [ProductId], [MovementType], [Quantity], [ReferenceType], [ReferenceId], [CreatedByUserId], [CreatedAt])
                    VALUES (NEWID(), @whId, @prodId, 'Purchase', 10, 'PurchaseOrder', @poId, 'seed-user', SYSUTCDATETIME());";
                seedCmd.Parameters.AddWithValue("@catId", catId);
                seedCmd.Parameters.AddWithValue("@uomId", uomId);
                seedCmd.Parameters.AddWithValue("@prodId", prodId);
                seedCmd.Parameters.AddWithValue("@whId", whId);
                seedCmd.Parameters.AddWithValue("@supId", supId);
                seedCmd.Parameters.AddWithValue("@poId", poId);
                seedCmd.Parameters.AddWithValue("@polId", polId);
                await seedCmd.ExecuteNonQueryAsync();
            }

            // 3. Upgrade to latest migration (AddGoodsReceiptAndCostSnapshots)
            await inventoryDb.Database.MigrateAsync();

            // 4. Verify snapshots & UnitCost backfilled cleanly and GoodsReceipt tables exist
            await using (var conn = new SqlConnection(testConn))
            {
                await conn.OpenAsync();
                await using var checkCmd = conn.CreateCommand();
                checkCmd.CommandText = @"
                    SELECT pol.ProductNameSnapshot, pol.ProductSkuSnapshot, sm.UnitCost, OBJECT_ID('dbo.GoodsReceipt')
                    FROM [PurchaseOrderLine] pol
                    INNER JOIN [StockMovement] sm ON sm.ReferenceId = pol.PurchaseOrderId AND sm.ProductId = pol.ProductId
                    WHERE pol.Id = @polId;";
                checkCmd.Parameters.AddWithValue("@polId", polId);
                await using var reader = await checkCmd.ExecuteReaderAsync();
                Assert.True(await reader.ReadAsync());
                Assert.Equal("Industrial Valve", reader.GetString(0));
                Assert.Equal("SKU-MIG-01", reader.GetString(1));
                Assert.Equal(24.50m, reader.GetDecimal(2));
                Assert.False(reader.IsDBNull(3));
            }
        }
        finally
        {
            await using var master = new SqlConnection(masterConn);
            await master.OpenAsync();
            await using var dropCmd = master.CreateCommand();
            dropCmd.CommandText = $@"
                IF DB_ID('{dbName}') IS NOT NULL
                BEGIN
                    ALTER DATABASE [{dbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{dbName}];
                END;";
            await dropCmd.ExecuteNonQueryAsync();
        }
    }

    private sealed class ProductionCorsFactory : WebApplicationFactory<Program>
    {
        private readonly string _invDb = "ProdCorsInv_" + Guid.NewGuid().ToString("N");
        private readonly string _idDb = "ProdCorsId_" + Guid.NewGuid().ToString("N");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=.;Database=UnusedInMemory;Trusted_Connection=True;");
            builder.UseSetting("Jwt:SigningKey", "super-strong-production-test-signing-key-32-chars-min!");
            builder.UseSetting("InitialAdmin:Email", "admin.prodtest@apexinventory.example");
            builder.UseSetting("InitialAdmin:Password", "ProdTest123!");
            builder.UseSetting("InitialAdmin:FullName", "Prod Test Admin");
            builder.UseSetting("Cors:AllowedOrigins", "https://demo.apexinventory.example");

            builder.ConfigureServices(services =>
            {
                var inv = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<InventoryDbContext>));
                if (inv != null) services.Remove(inv);
                var id = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<ApplicationIdentityDbContext>));
                if (id != null) services.Remove(id);

                services.AddDbContext<InventoryDbContext>(o => o.UseInMemoryDatabase(_invDb)
                    .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning)));
                services.AddDbContext<ApplicationIdentityDbContext>(o => o.UseInMemoryDatabase(_idDb)
                    .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning)));

                using var sp = services.BuildServiceProvider();
                using var scope = sp.CreateScope();
                scope.ServiceProvider.GetRequiredService<InventoryDbContext>().Database.EnsureCreated();
                scope.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>().Database.EnsureCreated();
            });
        }
    }

    [Fact]
    public async Task ProductionMode_HealthCheck_AndStrictCors_WorkAsExpected()
    {
        await using var prodFactory = new ProductionCorsFactory();
        var client = prodFactory.CreateClient();

        // 1. Health endpoint returns 200 OK
        var healthRes = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, healthRes.StatusCode);

        // 2. Allowed origin receives Access-Control-Allow-Origin
        var allowedReq = new HttpRequestMessage(HttpMethod.Get, "/health");
        allowedReq.Headers.Add("Origin", "https://demo.apexinventory.example");
        var allowedRes = await client.SendAsync(allowedReq);
        Assert.True(allowedRes.Headers.TryGetValues("Access-Control-Allow-Origin", out var allowedVals));
        Assert.Contains("https://demo.apexinventory.example", allowedVals);

        // 3. Unauthorized origin does NOT receive Access-Control-Allow-Origin
        var evilReq = new HttpRequestMessage(HttpMethod.Get, "/health");
        evilReq.Headers.Add("Origin", "https://evil.example");
        var evilRes = await client.SendAsync(evilReq);
        Assert.False(evilRes.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task SharedDemoAccounts_AreProtectedFromPasswordChange_RoleChange_Deactivation_AndAssignmentEdits()
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var identityDb = scope.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>();
        var inventoryDb = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();

        if (!await roleManager.RoleExistsAsync("Admin"))
            await roleManager.CreateAsync(new IdentityRole("Admin"));

        const string demoEmail = "admin.demo@apexinventory.example";
        var demoUser = await userManager.FindByEmailAsync(demoEmail);
        if (demoUser is null)
        {
            demoUser = new ApplicationUser
            {
                UserName = demoEmail,
                Email = demoEmail,
                EmailConfirmed = true,
                FullName = "Demo Admin",
                IsActive = true
            };
            await userManager.CreateAsync(demoUser, "DemoPass123!");
            await userManager.AddToRoleAsync(demoUser, "Admin");
        }

        var wh = new Warehouse { Id = Guid.NewGuid(), Name = "Demo WH", Code = "DMW-" + Guid.NewGuid().ToString("N")[..4], IsActive = true, CanAcceptAllCategories = true };
        inventoryDb.Warehouses.Add(wh);
        var assignment = new WarehouseAssignment
        {
            Id = Guid.NewGuid(),
            UserId = demoUser.Id,
            WarehouseId = wh.Id,
            Role = WarehouseAssignmentRole.Manager,
            IsActive = true,
            AssignedAt = DateTime.UtcNow
        };
        inventoryDb.WarehouseAssignments.Add(assignment);
        await inventoryDb.SaveChangesAsync();

        var profileSvc = scope.ServiceProvider.GetRequiredService<ProfileService>();
        var userMgmtSvc = scope.ServiceProvider.GetRequiredService<UserManagementService>();
        var assignmentSvc = scope.ServiceProvider.GetRequiredService<IWarehouseAssignmentService>();

        // 1. Password change blocked
        var pwdResult = await profileSvc.ChangePasswordAsync(demoUser.Id, new ChangeProfilePasswordRequest
        {
            CurrentPassword = "DemoPass123!",
            NewPassword = "NewPass123!"
        });
        Assert.NotNull(pwdResult);
        Assert.False(pwdResult!.Succeeded);
        Assert.Contains(pwdResult.Errors, e => e.Code == "ProtectedDemoAccount");

        // 2. Email/Username change blocked
        var (updResult, _) = await profileSvc.UpdateAsync(demoUser.Id, new UpdateProfileRequest
        {
            Username = "hijacked",
            Email = "hijacked@evil.example",
            DisplayName = "Demo Admin",
            CurrentPassword = "DemoPass123!"
        }, CancellationToken.None);
        Assert.NotNull(updResult);
        Assert.False(updResult!.Succeeded);
        Assert.Contains(updResult.Errors, e => e.Code == "ProtectedDemoAccount");

        // 3. Global role demotion blocked
        var roleResult = await userMgmtSvc.ChangeGlobalRoleAsync(demoUser.Id, new UpdateUserGlobalRoleRequest { GlobalRole = "Employee" }, "other-admin-id");
        Assert.Equal(UserManagementStatus.CannotModifySelf, roleResult.Status);

        // 4. Deactivation blocked
        var statusResult = await userMgmtSvc.ChangeStatusAsync(demoUser.Id, new UpdateUserStatusRequest { IsActive = false }, "other-admin-id");
        Assert.Equal(UserManagementStatus.CannotModifySelf, statusResult.Status);

        // 5. Warehouse assignment modification blocked
        var assignStatusResult = await assignmentSvc.ChangeStatusAsync(assignment.Id, new ChangeWarehouseAssignmentStatusRequest { IsActive = false });
        Assert.Equal(WarehouseAssignmentOperationStatus.ProtectedDemoAccount, assignStatusResult.Status);

        var assignRoleResult = await assignmentSvc.ChangeRoleAsync(assignment.Id, new ChangeWarehouseAssignmentRoleRequest { Role = WarehouseAssignmentRole.Employee });
        Assert.Equal(WarehouseAssignmentOperationStatus.ProtectedDemoAccount, assignRoleResult.Status);

        var otherWh = new Warehouse { Id = Guid.NewGuid(), Name = "Demo WH 2", Code = "DMW2-" + Guid.NewGuid().ToString("N")[..4], IsActive = true, CanAcceptAllCategories = true };
        inventoryDb.Warehouses.Add(otherWh);
        await inventoryDb.SaveChangesAsync();

        var assignCreateResult = await assignmentSvc.CreateAsync(new CreateWarehouseAssignmentRequest
        {
            UserId = demoUser.Id,
            WarehouseId = otherWh.Id,
            Role = WarehouseAssignmentRole.Manager
        });
        Assert.Equal(WarehouseAssignmentOperationStatus.ProtectedDemoAccount, assignCreateResult.Status);
    }

    private sealed class RateLimitTestFactory : WebApplicationFactory<Program>
    {
        private readonly string _invDb = "RateLimitInv_" + Guid.NewGuid().ToString("N");
        private readonly string _idDb = "RateLimitId_" + Guid.NewGuid().ToString("N");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=.;Database=UnusedInMemory;");
            builder.UseSetting("Jwt:SigningKey", "super-strong-production-test-signing-key-32-chars-min!");
            builder.UseSetting("InitialAdmin:Email", "admin.ratelimit@apexinventory.example");
            builder.UseSetting("InitialAdmin:Password", "ProdTest123!");
            builder.UseSetting("InitialAdmin:FullName", "Rate Limit Admin");
            builder.UseSetting("RateLimiting:AuthPermitPerMinute", "2");
            builder.UseSetting("RateLimiting:AiPermitPerMinute", "2");

            builder.ConfigureServices(services =>
            {
                var inv = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<InventoryDbContext>));
                if (inv != null) services.Remove(inv);
                var id = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<ApplicationIdentityDbContext>));
                if (id != null) services.Remove(id);

                services.AddDbContext<InventoryDbContext>(o => o.UseInMemoryDatabase(_invDb)
                    .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning)));
                services.AddDbContext<ApplicationIdentityDbContext>(o => o.UseInMemoryDatabase(_idDb)
                    .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning)));

                services.AddAuthentication("TestScheme")
                    .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("TestScheme", _ => { });
                services.Configure<AuthenticationOptions>(o =>
                {
                    o.DefaultAuthenticateScheme = "TestScheme";
                    o.DefaultChallengeScheme = "TestScheme";
                });

                using var sp = services.BuildServiceProvider();
                using var scope = sp.CreateScope();
                scope.ServiceProvider.GetRequiredService<InventoryDbContext>().Database.EnsureCreated();
                scope.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>().Database.EnsureCreated();
            });
        }
    }

    [Fact]
    public async Task RateLimiting_Enforces429_OnLoginAndAi_AndIgnoresSpoofedLeftmostXForwardedFor()
    {
        await using var rlFactory = new RateLimitTestFactory();
        var client = rlFactory.CreateClient();

        // 1. Spoofed leftmost X-Forwarded-For ("1.2.3.4" vs "9.9.9.9") with ForwardLimit=1
        //    must still resolve to the rightmost proxy-added IP ("198.51.100.10") and share the bucket!
        for (int i = 0; i < 2; i++)
        {
            var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            {
                Content = JsonContent.Create(new { email = "nobody@example.com", password = "WrongPassword1!" })
            };
            req.Headers.Add("X-Forwarded-For", i == 0 ? "1.2.3.4, 198.51.100.10" : "9.9.9.9, 198.51.100.10");
            var res = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        }

        // 3rd login attempt from same proxy-added IP with different spoofed leftmost IP -> 429 TooManyRequests
        var blockedLoginReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email = "nobody@example.com", password = "WrongPassword1!" })
        };
        blockedLoginReq.Headers.Add("X-Forwarded-For", "203.0.113.77, 198.51.100.10");
        var blockedLoginRes = await client.SendAsync(blockedLoginReq);
        Assert.Equal(HttpStatusCode.TooManyRequests, blockedLoginRes.StatusCode);

        // 2. AI endpoint rate limiting per authenticated user (limit = 2)
        for (int i = 0; i < 2; i++)
        {
            var aiReq = new HttpRequestMessage(HttpMethod.Post, "/api/assistant/chat")
            {
                Content = JsonContent.Create(new { message = "" }) // hits controller validation, still consumes AI rate limit
            };
            aiReq.Headers.Add(TestAuthHandler.UserIdHeader, "rate-limit-user-1");
            var aiRes = await client.SendAsync(aiReq);
            Assert.Equal(HttpStatusCode.BadRequest, aiRes.StatusCode);
        }

        var blockedAiReq = new HttpRequestMessage(HttpMethod.Post, "/api/assistant/chat")
        {
            Content = JsonContent.Create(new { message = "" })
        };
        blockedAiReq.Headers.Add(TestAuthHandler.UserIdHeader, "rate-limit-user-1");
        var blockedAiRes = await client.SendAsync(blockedAiReq);
        Assert.Equal(HttpStatusCode.TooManyRequests, blockedAiRes.StatusCode);
    }
}
