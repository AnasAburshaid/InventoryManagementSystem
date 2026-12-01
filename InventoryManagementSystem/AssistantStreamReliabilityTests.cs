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
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace InventoryManagementSystem.IntegrationTests;

public class AssistantStreamReliabilityTests
{
    [Fact]
    public async Task StreamMessage_NeverReturnsEmptyAfterMultipleToolCallsOrEmptyProviderStream()
    {
        var tool = new DummyTool();
        var mockClient = new MockOpenRouterClient();
        int turn = 0;

        mockClient.StreamHandler = req =>
        {
            turn++;
            if (turn <= 5)
            {
                return SingleToolCallStream($"call_{turn}", tool.Name, "{}");
            }

            // Final turn (6th iteration) has Tools == null (forced text answer), return empty stream to verify fallback
            Assert.Null(req.Tools);
            return EmptyStream();
        };

        var service = new AssistantService(
            mockClient,
            new AssistantToolRegistry([tool], NullLogger<AssistantToolRegistry>.Instance),
            NullLogger<AssistantService>.Instance);

        var events = new List<AssistantStreamEvent>();
        await foreach (var evt in service.StreamMessageAsync(
            new AssistantChatRequest { Message = "Check 3+ tools and reply" },
            new AssistantSecurityContext { UserId = "admin-1", IsAdmin = true }))
        {
            events.Add(evt);
        }

        Assert.Contains(events, e => e.Event == "token" && !string.IsNullOrWhiteSpace(e.Delta));
        Assert.Equal("done", events.Last().Event);
        Assert.Equal(6, turn);
    }

    [Fact]
    public async Task StreamMessage_DeliversMultiplePurchaseOrderProposalsInSameTurn()
    {
        var db = new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>()
            .UseInMemoryDatabase("MultiProposal_" + Guid.NewGuid().ToString("N")).Options);

        var cat = new Category { Id = Guid.NewGuid(), Name = "Hardware", IsActive = true };
        var unit = new UnitOfMeasure { Id = Guid.NewGuid(), Name = "Piece", Code = "pcs", IsActive = true };
        var p1 = new Product { Id = Guid.NewGuid(), Sku = "SKU-1", Name = "Hammer", CategoryId = cat.Id, UnitOfMeasureId = unit.Id, IsActive = true };
        var p2 = new Product { Id = Guid.NewGuid(), Sku = "SKU-2", Name = "Wrench", CategoryId = cat.Id, UnitOfMeasureId = unit.Id, IsActive = true };
        var wh = new Warehouse { Id = Guid.NewGuid(), Name = "Amman Central DC", Code = "WH-CENTRAL", IsActive = true, CanAcceptAllCategories = true };
        var s1 = new Supplier { Id = Guid.NewGuid(), Name = "Supplier A", IsActive = true, CanSupplyAllCategories = true, CanSupplyAllBrands = true };
        var s2 = new Supplier { Id = Guid.NewGuid(), Name = "Supplier B", IsActive = true, CanSupplyAllCategories = true, CanSupplyAllBrands = true };

        db.AddRange(cat, unit, p1, p2, wh, s1, s2,
            new SupplierProduct { Id = Guid.NewGuid(), SupplierId = s1.Id, ProductId = p1.Id, IsActive = true, IsPreferred = true, LastPurchasePrice = 10m },
            new SupplierProduct { Id = Guid.NewGuid(), SupplierId = s2.Id, ProductId = p2.Id, IsActive = true, IsPreferred = true, LastPurchasePrice = 15m });
        await db.SaveChangesAsync();

        var admin = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "admin-1"), new Claim(ClaimTypes.Role, "Admin")], "Test"));
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = admin } };
        var restrictions = new WarehouseRestrictionService(db);
        var capabilities = new SupplierCapabilityService(db);
        var stock = new SupplierStockService(db, capabilities);
        var orders = new PurchaseOrderService(db, accessor, new PurchaseOrderNumberGenerator(), capabilities, stock, restrictions, new AuditLogService(db, accessor));
        var planner = new PurchaseOrderProposalPlanner(db, new WarehouseAccess(db), restrictions, capabilities, stock);
        var proposalService = new PurchaseOrderProposalService(db, planner, orders, new EphemeralDataProtectionProvider(), TimeProvider.System);
        var tool = new PreparePurchaseOrderProposalTool(proposalService);

        var mockClient = new MockOpenRouterClient
        {
            StreamHandler = _ => TwoToolCallsStream(
                ("call_1", tool.Name, JsonSerializer.Serialize(new { warehouse = wh.Code, product = p1.Sku, stock_criterion = "zero" })),
                ("call_2", tool.Name, JsonSerializer.Serialize(new { warehouse = wh.Code, product = p2.Sku, stock_criterion = "zero" })))
        };

        var service = new AssistantService(
            mockClient,
            new AssistantToolRegistry([tool], NullLogger<AssistantToolRegistry>.Instance),
            NullLogger<AssistantService>.Instance);

        var security = new AssistantSecurityContext { Principal = admin, UserId = "admin-1", IsAdmin = true };
        var events = new List<AssistantStreamEvent>();
        await foreach (var evt in service.StreamMessageAsync(new AssistantChatRequest { Message = "Suggest 2 POs" }, security))
        {
            events.Add(evt);
        }

        Assert.Equal(2, events.Count(e => e.Event == "tool_complete"));
        var proposalEvent = Assert.Single(events, e => e.Event == "purchase_order_proposal");
        Assert.NotNull(proposalEvent.Proposals);
        Assert.Equal(2, proposalEvent.Proposals.Count);
        Assert.All(proposalEvent.Proposals, p => Assert.Equal(1m, Assert.Single(p.Lines).Quantity));
        Assert.Equal("done", events.Last().Event);
    }

    private static async IAsyncEnumerable<OpenRouterStreamChunk> SingleToolCallStream(string id, string name, string args)
    {
        yield return new OpenRouterStreamChunk
        {
            Choices = [new() { Delta = new OpenRouterStreamDelta { ToolCalls = [new OpenRouterToolCallChunk { Index = 0, Id = id, Type = "function", Function = new OpenRouterFunctionCallChunk { Name = name, Arguments = args } }] } }]
        };
        await Task.CompletedTask;
    }

    private static async IAsyncEnumerable<OpenRouterStreamChunk> TwoToolCallsStream(
        (string id, string name, string args) first,
        (string id, string name, string args) second)
    {
        yield return new OpenRouterStreamChunk
        {
            Choices = [new()
            {
                Delta = new OpenRouterStreamDelta
                {
                    ToolCalls =
                    [
                        new OpenRouterToolCallChunk { Index = 0, Id = first.id, Type = "function", Function = new OpenRouterFunctionCallChunk { Name = first.name, Arguments = first.args } },
                        new OpenRouterToolCallChunk { Index = 1, Id = second.id, Type = "function", Function = new OpenRouterFunctionCallChunk { Name = second.name, Arguments = second.args } }
                    ]
                }
            }]
        };
        await Task.CompletedTask;
    }

    private static async IAsyncEnumerable<OpenRouterStreamChunk> EmptyStream()
    {
        await Task.CompletedTask;
        yield break;
    }

    private sealed class DummyTool : IAssistantTool
    {
        public string Name => "dummy_tool";
        public string Description => "Dummy tool";
        public object ParametersSchema => new { type = "object" };
        public Task<string> ExecuteAsync(JsonElement arguments, AssistantSecurityContext securityContext, CancellationToken ct = default)
            => Task.FromResult("{\"ok\":true}");
    }
}
