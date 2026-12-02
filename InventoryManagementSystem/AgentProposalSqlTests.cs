using System.Security.Claims;
using System.Text.Json;
using InventoryManagementSystem.Business.Assistant.DTOs;
using InventoryManagementSystem.Business.Assistant.Security;
using InventoryManagementSystem.Business.Assistant.Services;
using InventoryManagementSystem.Business.Assistant.Tools;
using InventoryManagementSystem.Business.AuditLogs.Services;
using InventoryManagementSystem.Business.PurchaseOrders.Agent;
using InventoryManagementSystem.Business.PurchaseOrders.Services;
using InventoryManagementSystem.Business.Suppliers.Capabilities.Services;
using InventoryManagementSystem.Business.Suppliers.Stock.Services;
using InventoryManagementSystem.Business.WarehouseAssignments.Services;
using InventoryManagementSystem.Business.Warehouses.Restrictions.Services;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace InventoryManagementSystem.IntegrationTests;

[Collection("Agent proposal database")]
public class AgentProposalSqlTests : IAsyncLifetime
{
    private static readonly DbContextOptions<InventoryDbContext> Options =
        new DbContextOptionsBuilder<InventoryDbContext>()
            .UseSqlServer("Server=localhost;Database=InventoryManagementSystem_Agent_TestDb;Trusted_Connection=True;TrustServerCertificate=True;")
            .Options;

    private readonly IDataProtectionProvider _protection = new EphemeralDataProtectionProvider();
    private readonly TestClock _clock = new();
    private static readonly ClaimsPrincipal Admin = Principal("agent-sql-admin", "Admin");

    public async Task InitializeAsync()
    {
        await using var db = new InventoryDbContext(Options);
        await db.Database.EnsureCreatedAsync();
        await db.Database.ExecuteSqlRawAsync(
            "IF COL_LENGTH('dbo.WarehouseProductSetting', 'SellingPrice') IS NULL ALTER TABLE dbo.WarehouseProductSetting ADD SellingPrice decimal(18,2) NULL;");
        await db.Database.ExecuteSqlRawAsync(
            await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "add_purchase_order_proposal_outcome.sql")));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task PurchaseChatReturnsThePreparedProposalWithoutAProviderRefusal()
    {
        await using var db = new InventoryDbContext(Options);
        var data = await SeedAsync(db);
        var tool = new PreparePurchaseOrderProposalTool(Service(db, Admin));
        var provider = new MockOpenRouterClient();
        var calls = 0;
        provider.Handler = _ => Task.FromResult(new OpenRouterChatResponse
        {
            Choices = [new() { Message = ++calls == 1
                ? new OpenRouterMessage { ToolCalls = [new OpenRouterToolCall
                {
                    Id = "purchase",
                    Type = "function",
                    Function = new OpenRouterFunctionCall
                    {
                        Name = tool.Name,
                        Arguments = JsonSerializer.Serialize(new { warehouse = data.WarehouseId, product = data.Sku, stock_criterion = "requested" })
                    }
                }] }
                : new OpenRouterMessage { Content = "I cannot do that." }
            }]
        });
        var assistant = new AssistantService(provider, new AssistantToolRegistry([tool], NullLogger<AssistantToolRegistry>.Instance),
            NullLogger<AssistantService>.Instance);
        var context = new AssistantSecurityContext { Principal = Admin, IsAdmin = true };
        var response = await assistant.ProcessMessageAsync(new AssistantChatRequest { Message = $"Purchase {data.Sku}." }, context);

        Assert.Single(context.PurchaseOrderProposals);
        Assert.DoesNotContain("cannot", response.Reply, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Approve and create draft", response.Reply);
        Assert.Equal(1, calls);
        Assert.False(await db.PurchaseOrders.AnyAsync(order => order.WarehouseId == data.WarehouseId));
    }

    [Fact]
    public async Task ConcurrentApprovalAndRetryCreateOneDraftWithAuditedTerms()
    {
        await using var db = new InventoryDbContext(Options);
        var data = await SeedAsync(db);
        var tool = new PreparePurchaseOrderProposalTool(Service(db, Admin));
        var security = new AssistantSecurityContext { Principal = Admin };
        var modelVisible = await tool.ExecuteAsync(JsonSerializer.SerializeToElement(
            new { warehouse = data.WarehouseId, product = data.Sku, stock_criterion = "zero" }), security);
        var proposal = Assert.Single(security.PurchaseOrderProposals);
        Assert.DoesNotContain(proposal.Token, modelVisible);
        Assert.Empty(await db.PurchaseOrderProposalOutcomes.Where(row => row.Id == proposal.Id).ToListAsync());
        Assert.False(await db.PurchaseOrders.AnyAsync(order => order.WarehouseId == data.WarehouseId));
        Assert.Equal(25m, Assert.Single(proposal.Lines).Quantity);
        Assert.Equal(62.50m, proposal.EstimatedTotal);

        var responses = await Task.WhenAll(ApplyInNewScope(proposal, "approve", Admin), ApplyInNewScope(proposal, "approve", Admin));
        Assert.All(responses, response => Assert.Equal("approved", response.Status));
        var id = responses[0].PurchaseOrder!.Id;
        Assert.Equal(id, responses[1].PurchaseOrder!.Id);

        _clock.Advance(TimeSpan.FromMinutes(16));
        Assert.Equal(id, (await ApplyInNewScope(proposal, "approve", Admin)).PurchaseOrder!.Id);
        var draft = await db.PurchaseOrders.Include(order => order.PurchaseOrderLines)
            .SingleAsync(order => order.WarehouseId == data.WarehouseId);
        Assert.Equal("Draft", draft.Status);
        Assert.Equal(25m, Assert.Single(draft.PurchaseOrderLines).QuantityOrdered);
        Assert.Equal(1, await db.AuditLogs.CountAsync(log => log.WarehouseId == data.WarehouseId && log.Action == "CreatePurchaseOrder"));
        Assert.False(await db.SupplierStockMovements.AnyAsync(m => m.SupplierId == data.SupplierId));
    }

    [Fact]
    public async Task PermissionsRevisionsPricesAndExpiryAreCheckedBeforeWriting()
    {
        await using var db = new InventoryDbContext(Options);
        var data = await SeedAsync(db);
        var supervisor = Principal(data.Supervisor, "User");
        var employee = Principal(data.Employee, "User");
        var other = Principal("agent-other-admin", "Admin");

        Assert.Empty((await Service(db, employee).PrepareAsync(employee, data.WarehouseId.ToString(), null, data.Sku, "low", default)).Proposals);
        Assert.Empty((await Service(db, supervisor).PrepareAsync(supervisor, Guid.NewGuid().ToString(), null, data.Sku, "zero", default)).Proposals);
        var original = Assert.Single((await Service(db, supervisor).PrepareAsync(
            supervisor, data.WarehouseId.ToString(), null, data.Sku, "low", default)).Proposals);

        Assert.Equal("forbidden", (await ApplyInNewScope(original, "approve", other)).Status);
        var changed = await ApplyInNewScope(original, "edit", supervisor, new ProposalEditRequest
        {
            Lines = [new ProposalTerms(data.ProductId, 12m, 2.75m, "Written supplier quote")]
        });
        var revised = changed.Proposal!;
        Assert.Equal("edited", changed.Status);
        Assert.Equal(2, revised.Revision);
        Assert.Equal(33m, revised.EstimatedTotal);
        var editRetry = await ApplyInNewScope(original, "edit", supervisor, new ProposalEditRequest
        {
            Lines = [new ProposalTerms(data.ProductId, 12m, 2.75m, "Written supplier quote")]
        });
        Assert.Equal(revised.Token, editRetry.Proposal!.Token);
        Assert.Equal("stale", (await ApplyInNewScope(original, "approve", supervisor)).Status);

        var catalog = await db.SupplierProducts.SingleAsync(link => link.ProductId == data.ProductId);
        catalog.LastPurchasePrice = 4m;
        await db.SaveChangesAsync();
        Assert.Equal("stale", (await ApplyInNewScope(revised, "approve", supervisor)).Status);
        Assert.Equal("cancelled", (await ApplyInNewScope(revised, "cancel", supervisor)).Status);
        Assert.Equal("stale", (await ApplyInNewScope(revised, "approve", supervisor)).Status);

        var fresh = Assert.Single((await Service(db, supervisor).PrepareAsync(
            supervisor, data.WarehouseId.ToString(), null, data.Sku, "zero", default)).Proposals);
        _clock.Advance(TimeSpan.FromMinutes(16));
        Assert.Equal("expired", (await ApplyInNewScope(fresh, "approve", supervisor)).Status);
        Assert.False(await db.PurchaseOrders.AnyAsync(order => order.WarehouseId == data.WarehouseId));
    }

    [Fact]
    public async Task MissingPriceIsVisibleAndAssignmentRevocationBlocksApproval()
    {
        await using var db = new InventoryDbContext(Options);
        var data = await SeedAsync(db);
        var supervisor = Principal(data.Supervisor, "User");
        var link = await db.SupplierProducts.SingleAsync(item => item.ProductId == data.ProductId);
        link.LastPurchasePrice = null;
        await db.SaveChangesAsync();
        var incomplete = Assert.Single((await Service(db, supervisor).PrepareAsync(
            supervisor, data.WarehouseId.ToString(), null, data.Sku, "zero", default)).Proposals);
        Assert.Null(Assert.Single(incomplete.Lines).UnitPrice);
        Assert.Equal("invalid", (await ApplyInNewScope(incomplete, "approve", supervisor)).Status);

        link.IsActive = false;
        await db.SaveChangesAsync();
        var missing = await Service(db, supervisor).PrepareAsync(
            supervisor, data.WarehouseId.ToString(), null, data.Sku, "zero", default);
        Assert.Empty(missing.Proposals);
        Assert.Contains(missing.Warnings, warning => warning.Contains("no eligible active supplier"));

        var assignment = await db.WarehouseAssignments.SingleAsync(a => a.UserId == data.Supervisor);
        assignment.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Equal("forbidden", (await ApplyInNewScope(incomplete, "approve", supervisor)).Status);
        Assert.False(await db.PurchaseOrders.AnyAsync(order => order.WarehouseId == data.WarehouseId));
    }

    [Fact]
    public async Task FailureRecordingTheOutcomeRollsBackTheDraftAndAudit()
    {
        await using var db = new InventoryDbContext(Options);
        var data = await SeedAsync(db);
        var proposal = Assert.Single((await Service(db, Admin).PrepareAsync(
            Admin, data.WarehouseId.ToString(), null, data.Sku, "zero", default)).Proposals);
        var failingOptions = new DbContextOptionsBuilder<InventoryDbContext>(Options)
            .AddInterceptors(new FailOnOutcome()).Options;

        await using (var failing = new InventoryDbContext(failingOptions))
            await Assert.ThrowsAsync<InvalidOperationException>(() => Service(failing, Admin)
                .ActAsync(Admin, proposal.WarehouseId, proposal.Id, proposal.Token, "approve", null, default));

        Assert.False(await db.PurchaseOrders.AnyAsync(order => order.WarehouseId == data.WarehouseId));
        Assert.False(await db.AuditLogs.AnyAsync(log => log.WarehouseId == data.WarehouseId));
        Assert.False(await db.PurchaseOrderProposalOutcomes.AnyAsync(outcome => outcome.Id == proposal.Id));
        Assert.Equal("approved", (await ApplyInNewScope(proposal, "approve", Admin)).Status);
    }

    private sealed class FailOnOutcome : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<PurchaseOrderProposalOutcome>()
                .Any(entry => entry.Entity.PurchaseOrderId.HasValue))
                throw new InvalidOperationException("Simulated failure while recording the proposal outcome.");
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private async Task<ProposalActionResult> ApplyInNewScope(PurchaseOrderProposal proposal, string action,
        ClaimsPrincipal user, ProposalEditRequest? edit = null)
    {
        await using var db = new InventoryDbContext(Options);
        return await Service(db, user).ActAsync(user, proposal.WarehouseId, proposal.Id, proposal.Token, action, edit, default);
    }

    private PurchaseOrderProposalService Service(InventoryDbContext db, ClaimsPrincipal user)
    {
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } };
        var restrictions = new WarehouseRestrictionService(db);
        var capabilities = new SupplierCapabilityService(db);
        var stock = new SupplierStockService(db, capabilities);
        var orders = new PurchaseOrderService(db, accessor, new PurchaseOrderNumberGenerator(),
            capabilities, stock, restrictions, new AuditLogService(db, accessor));
        var planner = new PurchaseOrderProposalPlanner(db, new WarehouseAccess(db), restrictions, capabilities, stock);
        return new PurchaseOrderProposalService(db, planner, orders, _protection, _clock);
    }

    private static ClaimsPrincipal Principal(string id, string role) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id), new Claim(ClaimTypes.Role, role)], "Test"));

    private static async Task<(Guid WarehouseId, Guid ProductId, Guid SupplierId, string Sku, string Supervisor, string Employee)> SeedAsync(InventoryDbContext db)
    {
        var tag = Guid.NewGuid().ToString("N")[..8];
        var category = new Category { Id = Guid.NewGuid(), Name = "Agent category " + tag, IsActive = true };
        var unit = new UnitOfMeasure { Id = Guid.NewGuid(), Name = "Agent unit " + tag, Code = "u" + tag, IsActive = true };
        var product = new Product { Id = Guid.NewGuid(), Sku = "AGENT-" + tag, Name = "Agent product",
            CategoryId = category.Id, UnitOfMeasureId = unit.Id, IsActive = true };
        var warehouse = new Warehouse { Id = Guid.NewGuid(), Name = "Agent warehouse " + tag, Code = "w" + tag,
            Address = "Test address", IsActive = true, CanAcceptAllCategories = true };
        var supplier = new Supplier { Id = Guid.NewGuid(), Name = "Agent supplier " + tag, IsActive = true,
            CanSupplyAllCategories = true, CanSupplyAllBrands = true };
        var supervisor = "supervisor-" + tag;
        var employee = "employee-" + tag;

        db.AddRange(category, unit, product, warehouse, supplier,
            new SupplierProduct { Id = Guid.NewGuid(), SupplierId = supplier.Id, ProductId = product.Id,
                IsActive = true, IsPreferred = true, LastPurchasePrice = 2.50m, LeadTimeDays = 3 },
            new WarehouseProductSetting { Id = Guid.NewGuid(), WarehouseId = warehouse.Id, ProductId = product.Id,
                ReorderPoint = 5m, TargetStockLevel = 25m, MinOrderQuantity = 2m, IsActive = true },
            new WarehouseAssignment { Id = Guid.NewGuid(), WarehouseId = warehouse.Id, UserId = supervisor,
                Role = WarehouseAssignmentRole.Supervisor, IsActive = true },
            new WarehouseAssignment { Id = Guid.NewGuid(), WarehouseId = warehouse.Id, UserId = employee,
                Role = WarehouseAssignmentRole.Employee, IsActive = true });
        await db.SaveChangesAsync();
        return (warehouse.Id, product.Id, supplier.Id, product.Sku, supervisor, employee);
    }

    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan time) => _now += time;
    }
}

[CollectionDefinition("Agent proposal database", DisableParallelization = true)]
public sealed class AgentProposalDatabaseCollection;

