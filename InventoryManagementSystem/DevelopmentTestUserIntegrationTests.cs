using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using InventoryManagementSystem.API.Development;
using InventoryManagementSystem.Business.Authentication.DTOs;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Identity;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace InventoryManagementSystem.IntegrationTests;

public sealed class DevelopmentTestUserIntegrationTests
{
    [Fact]
    public async Task ProvisioningIsRepeatableAndRealTokensEnforceTheExpectedWarehouseRoles()
    {
        using var factory = new BearerFactory();
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<DevelopmentTestUserSeeder>();
        var locations = await AddLocationsAsync(db);
        var password = NewPassword();
        var admin = Assert.Single(await users.GetUsersInRoleAsync("Admin"));
        var adminHash = admin.PasswordHash;

        Assert.Equal(7, await seeder.ProvisionAsync(password));
        Assert.Equal(0, await seeder.ProvisionAsync(NewPassword()));
        Assert.Equal(8, await users.Users.CountAsync());
        Assert.Equal(8, await db.WarehouseAssignments.CountAsync());
        Assert.Equal(admin.Id, Assert.Single(await users.GetUsersInRoleAsync("Admin")).Id);
        Assert.Equal(adminHash, (await users.FindByIdAsync(admin.Id))!.PasswordHash);

        var expectations = new Dictionary<string, (string Site, WarehouseAssignmentRole Role, bool Active)[]>
        {
            ["manager.amman"] = [("Amman", WarehouseAssignmentRole.Manager, true)],
            ["supervisor.amman"] = [("Amman", WarehouseAssignmentRole.Supervisor, true)],
            ["employee.amman"] = [("Amman", WarehouseAssignmentRole.Employee, true)],
            ["employee.zarqa"] = [("Zarqa", WarehouseAssignmentRole.Employee, true)],
            ["regional.manager"] = [("Zarqa", WarehouseAssignmentRole.Manager, true), ("Irbid", WarehouseAssignmentRole.Supervisor, true)],
            ["unassigned.user"] = [],
            ["revoked.user"] = [("Amman", WarehouseAssignmentRole.Supervisor, false), ("Zarqa", WarehouseAssignmentRole.Employee, true)]
        };
        foreach (var (alias, assignments) in expectations)
        {
            using var client = factory.CreateClient();
            var login = await SignInAsync(client, alias + "@inventory.example.test", password);
            Assert.Empty(login.Roles);
            var saved = await db.WarehouseAssignments.AsNoTracking().Where(row => row.UserId == login.UserId).ToListAsync();
            Assert.Equal(assignments.Length, saved.Count);
            foreach (var assignment in assignments)
                Assert.Contains(saved, row => row.WarehouseId == locations[assignment.Site] &&
                    row.Role == assignment.Role && row.IsActive == assignment.Active);

            foreach (var (site, warehouseId) in locations)
            {
                var allowed = assignments.Any(assignment => assignment.Site == site && assignment.Active);
                var elevated = assignments.Any(assignment => assignment.Site == site && assignment.Active &&
                    assignment.Role != WarehouseAssignmentRole.Employee);
                var prefix = $"/api/warehouses/{warehouseId}/stock-movements/products/{Guid.Empty}";
                Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.Forbidden,
                    (await client.GetAsync(prefix + "/current-stock")).StatusCode);
                Assert.Equal(elevated ? HttpStatusCode.OK : HttpStatusCode.Forbidden,
                    (await client.GetAsync(prefix)).StatusCode);
            }
        }

        using var adminClient = factory.CreateClient();
        var adminLogin = await SignInAsync(adminClient, admin.Email!, config["InitialAdmin:Password"]!);
        Assert.Contains("Admin", adminLogin.Roles);
        foreach (var warehouseId in locations.Values)
            Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync(
                $"/api/warehouses/{warehouseId}/stock-movements/products/{Guid.Empty}/current-stock")).StatusCode);

        using var revokedClient = factory.CreateClient();
        var revoked = await SignInAsync(revokedClient, "revoked.user@inventory.example.test", password);
        var zarqa = await db.WarehouseAssignments.SingleAsync(a => a.UserId == revoked.UserId && a.WarehouseId == locations["Zarqa"]);
        zarqa.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await revokedClient.GetAsync(
            $"/api/warehouses/{locations["Zarqa"]}/stock-movements/products/{Guid.Empty}/current-stock")).StatusCode);
        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => seeder.ProvisionAsync(password));
        Assert.False(zarqa.IsActive);
    }

    [Fact]
    public async Task ProvisioningRefusesProductionBeforeTouchingIdentity()
    {
        using var factory = new BearerFactory("Production");
        using var scope = factory.Services.CreateScope();
        var seeder = scope.ServiceProvider.GetRequiredService<DevelopmentTestUserSeeder>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var before = await users.Users.CountAsync();

        var error = await Assert.ThrowsAnyAsync<InvalidOperationException>(() => seeder.ProvisionAsync(NewPassword()));

        Assert.Equal("Test user provisioning requires Development.", error.Message);
        Assert.Equal(before, await users.Users.CountAsync());
    }

    [Theory]
    [InlineData("Server=.;Database=InventoryWarehouseManagementDB;Trusted_Connection=True;TrustServerCertificate=True;", true)]
    [InlineData("Server=localhost;Database=InventoryWarehouseManagementDB;Integrated Security=True;TrustServerCertificate=True", true)]
    [InlineData("Server=lpc:localhost;Database=InventoryWarehouseManagementDB;Integrated Security=True;TrustServerCertificate=True", true)]
    [InlineData("Server=(local);Database=InventoryWarehouseManagementDB;Trusted_Connection=True;", true)]
    [InlineData("Server=127.0.0.1;Database=InventoryWarehouseManagementDB;Trusted_Connection=True;", true)]
    [InlineData("Server=prod-sql.example.com;Database=InventoryWarehouseManagementDB;Trusted_Connection=True;", false)]
    [InlineData("Server=.;Database=OtherDb;Trusted_Connection=True;", false)]
    [InlineData("Server=.;Database=InventoryWarehouseManagementDB;User Id=sa;Password=Secret;", false)]
    [InlineData("Server=.;Database=InventoryWarehouseManagementDB;Trusted_Connection=True;AttachDbFilename=C:\\temp\\db.mdf;", false)]
    [InlineData("Server=.;Database=InventoryWarehouseManagementDB;Trusted_Connection=True;Failover Partner=mirror;", false)]
    [InlineData("", false)]
    public void IsLocalDemoConnection_AcceptsLocalDemoAliasesAndRejectsUnsafeTargets(
        string connectionString, bool expected)
    {
        Assert.Equal(expected, DevelopmentTestUserCommand.IsLocalDemoConnection(connectionString));
    }

    [Fact]
    public async Task UnassignedAndRevokedUsers_EnforceWarehouseListProfileAndAntiEnumerationRules()
    {
        using var factory = new BearerFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<DevelopmentTestUserSeeder>();
        var locations = await AddLocationsAsync(db);
        var password = NewPassword();

        Assert.Equal(7, await seeder.ProvisionAsync(password));

        using var unassignedClient = factory.CreateClient();
        await SignInAsync(unassignedClient, "unassigned.user@inventory.example.test", password);
        var unassignedWarehouses = await unassignedClient.GetFromJsonAsync<System.Text.Json.JsonElement[]>("/api/warehouses");
        Assert.NotNull(unassignedWarehouses);
        Assert.Empty(unassignedWarehouses);
        foreach (var warehouseId in locations.Values)
            Assert.Equal(HttpStatusCode.NotFound, (await unassignedClient.GetAsync($"/api/warehouses/{warehouseId}")).StatusCode);

        var unassignedProfile = await unassignedClient.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/auth/me");
        Assert.False(unassignedProfile.GetProperty("hasGlobalAccess").GetBoolean());
        Assert.Empty(unassignedProfile.GetProperty("warehouseAssignments").EnumerateArray());

        using var revokedClient = factory.CreateClient();
        await SignInAsync(revokedClient, "revoked.user@inventory.example.test", password);
        var revokedWarehouses = await revokedClient.GetFromJsonAsync<System.Text.Json.JsonElement[]>("/api/warehouses");
        Assert.NotNull(revokedWarehouses);
        var visibleWarehouse = Assert.Single(revokedWarehouses);
        Assert.Equal(locations["Zarqa"], visibleWarehouse.GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await revokedClient.GetAsync($"/api/warehouses/{locations["Amman"]}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await revokedClient.GetAsync($"/api/warehouses/{locations["Zarqa"]}")).StatusCode);
    }

    private static string NewPassword() => "Aa1!" + Guid.NewGuid().ToString("N");

    private static async Task<LoginResponse> SignInAsync(HttpClient client, string email, string password)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return login;
    }

    private static async Task<Dictionary<string, Guid>> AddLocationsAsync(InventoryDbContext db)
    {
        var locations = new Dictionary<string, Guid>();
        foreach (var (key, name, code) in new[]
        {
            ("Amman", "Amman Central DC", "WH-CENTRAL"),
            ("Zarqa", "Zarqa Cold Storage", "WH-COLD"),
            ("Irbid", "Irbid Tech Hub", "WH-TECH")
        })
        {
            locations[key] = Guid.NewGuid();
            db.Warehouses.Add(new Warehouse { Id = locations[key], Name = name, Code = code, IsActive = true });
        }
        await db.SaveChangesAsync();
        return locations;
    }

    private sealed class BearerFactory(string environment = "Development") : CustomWebApplicationFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(environment);
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=.;Database=UnusedInMemory;");
            builder.UseSetting("Jwt:SigningKey", "integration-test-signing-key-minimum-32-characters!");
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = "Server=.;Database=UnusedInMemory;",
                    ["InitialAdmin:Email"] = "integration.admin@inventory.example.test",
                    ["InitialAdmin:Password"] = NewPassword(),
                    ["InitialAdmin:FullName"] = "Integration Test Admin"
                }));
            base.ConfigureWebHost(builder);
            builder.ConfigureServices(services => services.PostConfigure<AuthenticationOptions>(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultForbidScheme = JwtBearerDefaults.AuthenticationScheme;
            }));
        }
    }
}
