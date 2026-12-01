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
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace InventoryManagementSystem.IntegrationTests;

public class AssistantPurchaseOrderAgentTests
{
    private static InventoryDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<InventoryDbContext>()
            .UseInMemoryDatabase("PoAgent_" + Guid.NewGuid().ToString("N"))
            .Options);

    private static ClaimsPrincipal Principal(string userId, string role) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim(ClaimTypes.Role, role)
        ], "Test"));

    private static (AssistantToolRegistry Registry, PurchaseOrderProposalService ProposalService) BuildTools(
        InventoryDbContext db, ClaimsPrincipal user)
    {
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } };
        var restrictions = new WarehouseRestrictionService(db);
        var capabilities = new SupplierCapabilityService(db);
        var stock = new SupplierStockService(db, capabilities);
        var orders = new PurchaseOrderService(db, accessor, new PurchaseOrderNumberGenerator(),
            capabilities, stock, restrictions, new AuditLogService(db, accessor));
        var planner = new PurchaseOrderProposalPlanner(db, new WarehouseAccess(db), restrictions, capabilities, stock);
        var proposalService = new PurchaseOrderProposalService(
            db, planner, orders, new EphemeralDataProtectionProvider(), TimeProvider.System);

        var tools = new IAssistantTool[]
        {
            new GetWarehouseInventoryTool(db),
            new GetProductsTool(db),
            new PreparePurchaseOrderProposalTool(proposalService)
        };
        return (new AssistantToolRegistry(tools, NullLogger<AssistantToolRegistry>.Instance), proposalService);
    }

    private static async Task<(Warehouse SaltHub, Warehouse OtherWh, Product ZeroA, Product ZeroB, Product InStock)> SeedWarehouseAsync(
        InventoryDbContext db, string supervisorId)
    {
        var catA = new Category { Id = Guid.NewGuid(), Name = "Industrial Safety", IsActive = true };
        var catB = new Category { Id = Guid.NewGuid(), Name = "Power Tools", IsActive = true };
        var catC = new Category { Id = Guid.NewGuid(), Name = "In-Stock Fasteners", IsActive = true };
        var unit = new UnitOfMeasure { Id = Guid.NewGuid(), Name = "Piece", Code = "pcs", IsActive = true };

        var zeroA = new Product { Id = Guid.NewGuid(), Sku = "SAFE-001", Name = "Safety Helmet", CategoryId = catA.Id, UnitOfMeasureId = unit.Id, IsActive = true };
        var zeroB = new Product { Id = Guid.NewGuid(), Sku = "TOOL-002", Name = "Cordless Drill", CategoryId = catB.Id, UnitOfMeasureId = unit.Id, IsActive = true };
        var inStock = new Product { Id = Guid.NewGuid(), Sku = "FAST-003", Name = "Steel Bolt", CategoryId = catC.Id, UnitOfMeasureId = unit.Id, IsActive = true };

        var saltHub = new Warehouse { Id = Guid.NewGuid(), Name = "Salt Equipment Hub", Code = "WH-APPL", IsActive = true, CanAcceptAllCategories = true };
        var otherWh = new Warehouse { Id = Guid.NewGuid(), Name = "Amman Central DC", Code = "WH-CENTRAL", IsActive = true, CanAcceptAllCategories = true };

        var supA = new Supplier { Id = Guid.NewGuid(), Name = "Jordan Safety Co", IsActive = true, CanSupplyAllCategories = true, CanSupplyAllBrands = true };
        var supB = new Supplier { Id = Guid.NewGuid(), Name = "Atlas Tools Ltd", IsActive = true, CanSupplyAllCategories = true, CanSupplyAllBrands = true };

        db.AddRange(catA, catB, catC, unit, zeroA, zeroB, inStock, saltHub, otherWh, supA, supB,
            new SupplierProduct { Id = Guid.NewGuid(), SupplierId = supA.Id, ProductId = zeroA.Id, IsActive = true, IsPreferred = true, LastPurchasePrice = 18.50m, LeadTimeDays = 3 },
            new SupplierProduct { Id = Guid.NewGuid(), SupplierId = supB.Id, ProductId = zeroB.Id, IsActive = true, IsPreferred = true, LastPurchasePrice = 95.00m, LeadTimeDays = 5 },
            new WarehouseProductSetting { Id = Guid.NewGuid(), WarehouseId = saltHub.Id, ProductId = zeroA.Id, ReorderPoint = 5m, TargetStockLevel = 20m, MinOrderQuantity = 5m, IsActive = true },
            new WarehouseProductSetting { Id = Guid.NewGuid(), WarehouseId = saltHub.Id, ProductId = zeroB.Id, ReorderPoint = 2m, TargetStockLevel = 8m, MinOrderQuantity = 2m, IsActive = true },
            new StockMovement { Id = Guid.NewGuid(), WarehouseId = saltHub.Id, ProductId = inStock.Id, Type = StockMovementType.Purchase, Quantity = 50m, CreatedAt = DateTime.UtcNow, CreatedByUserId = "admin-1" },
            new WarehouseAssignment { Id = Guid.NewGuid(), UserId = supervisorId, WarehouseId = saltHub.Id, Role = WarehouseAssignmentRole.Supervisor, IsActive = true });

        await db.SaveChangesAsync();
        return (saltHub, otherWh, zeroA, zeroB, inStock);
    }

    [Fact]
    public async Task AgentAsksForMissingWarehouse_ThenDiscoversZeroStockCategoriesAndPreparesTwoProposalsWithoutCreatingOrders()
    {
        await using var db = CreateDb();
        var admin = Principal("admin-1", "Admin");
        var (saltHub, _, _, _, _) = await SeedWarehouseAsync(db, "sup-1");
        var (registry, _) = BuildTools(db, admin);

        // Turn 1: User asks for 2 POs without warehouse -> asks for warehouse
        var mockClient = new MockOpenRouterClient();
        mockClient.Handler = _ => Task.FromResult(new OpenRouterChatResponse
        {
            Choices = [new() { Message = new OpenRouterMessage { Role = "assistant", Content = "Which warehouse should I prepare the two purchase order proposals for?" } }]
        });
        var assistant = new AssistantService(mockClient, registry, NullLogger<AssistantService>.Instance);

        var turn1 = await assistant.ProcessMessageAsync(
            new AssistantChatRequest { Message = "Suggest 2 purchase orders for 1 warehouse with categories at 0 stock." },
            new AssistantSecurityContext { Principal = admin, UserId = "admin-1", IsAdmin = true });

        Assert.Contains("warehouse", turn1.Reply, StringComparison.OrdinalIgnoreCase);
        Assert.True(turn1.Proposals is null || turn1.Proposals.Count == 0);

        // Turn 2: User supplies "Salt Equipment Hub" -> agent inspects zero-stock inventory, then calls prepare_purchase_order_proposal
        int callNum = 0;
        mockClient.Handler = req =>
        {
            callNum++;
            // Follow-up history preserves Turn 1 and Turn 2
            Assert.Contains(req.Messages, m => m.Content != null && m.Content.Contains("Salt Equipment Hub"));
            if (callNum == 1)
            {
                return Task.FromResult(new OpenRouterChatResponse
                {
                    Choices = [new()
                    {
                        Message = new OpenRouterMessage
                        {
                            Role = "assistant",
                            ToolCalls = [new OpenRouterToolCall
                            {
                                Id = "inv_1",
                                Function = new OpenRouterFunctionCall
                                {
                                    Name = "get_warehouse_inventory",
                                    Arguments = JsonSerializer.Serialize(new { warehouse_name_or_id = "Salt Equipment Hub", include_zero_stock = true })
                                }
                            }]
                        }
                    }]
                });
            }

            // Verify inventory tool returned actual zero-stock categories (Industrial Safety, Power Tools) and not Office Supplies
            var toolOutput = req.Messages.Last(m => m.Role == "tool").Content!;
            Assert.Contains("Industrial Safety", toolOutput);
            Assert.Contains("Power Tools", toolOutput);
            Assert.DoesNotContain("Office Supplies", toolOutput);

            return Task.FromResult(new OpenRouterChatResponse
            {
                Choices = [new()
                {
                    Message = new OpenRouterMessage
                    {
                        Role = "assistant",
                        ToolCalls = [new OpenRouterToolCall
                        {
                            Id = "po_1",
                            Function = new OpenRouterFunctionCall
                            {
                                Name = "prepare_purchase_order_proposal",
                                Arguments = JsonSerializer.Serialize(new { warehouse = "Salt Equipment Hub", stock_criterion = "zero", max_proposals = 2 })
                            }
                        }]
                    }
                }]
            });
        };

        var security2 = new AssistantSecurityContext { Principal = admin, UserId = "admin-1", IsAdmin = true };
        var turn2 = await assistant.ProcessMessageAsync(
            new AssistantChatRequest
            {
                Message = "Salt Equipment Hub",
                History =
                [
                    new() { Role = "user", Content = "Suggest 2 purchase orders for 1 warehouse with categories at 0 stock." },
                    new() { Role = "assistant", Content = turn1.Reply }
                ]
            },
            security2);

        // Prepared 2 distinct proposals, zero actual PurchaseOrders created before approval
        Assert.Equal(2, security2.PurchaseOrderProposals.Count);
        Assert.False(await db.PurchaseOrders.AnyAsync(po => po.WarehouseId == saltHub.Id));

        // User-friendly summary includes required details and zero raw tool-call syntax
        Assert.Contains("Salt Equipment Hub", turn2.Reply);
        Assert.Contains("Industrial Safety", turn2.Reply);
        Assert.Contains("Power Tools", turn2.Reply);
        Assert.Contains("Jordan Safety Co", turn2.Reply);
        Assert.Contains("Atlas Tools Ltd", turn2.Reply);
        Assert.Contains("20 pcs", turn2.Reply);
        Assert.Contains("8 pcs", turn2.Reply);
        Assert.Contains("awaiting your review and approval", turn2.Reply);
        Assert.DoesNotContain("<tool_call", turn2.Reply);
        Assert.DoesNotContain("<function=", turn2.Reply);
    }

    [Fact]
    public async Task AgentRespectsWarehouseAuthorization_AndExplainsMissingPricingOrSingleProposalLimitation()
    {
        await using var db = CreateDb();
        var (saltHub, otherWh, zeroA, zeroB, _) = await SeedWarehouseAsync(db, "sup-1");

        // Remove price on zeroA and deactivate zeroB so only 1 proposal with missing price can be formed
        var spA = await db.SupplierProducts.SingleAsync(sp => sp.ProductId == zeroA.Id);
        spA.LastPurchasePrice = null;
        zeroB.IsActive = false;
        await db.SaveChangesAsync();

        var supervisor = Principal("sup-1", "User");
        var (_, proposalService) = BuildTools(db, supervisor);

        // Unauthorized warehouse returns no proposals and clear guidance
        var unauthorized = await proposalService.PrepareAsync(supervisor, otherWh.Name, null, null, "zero", default, maxProposals: 2);
        Assert.Empty(unauthorized.Proposals);
        Assert.Contains(unauthorized.Warnings, w => w.Contains("Choose an active warehouse where you can create purchase orders.", StringComparison.OrdinalIgnoreCase));

        // Authorized warehouse with only 1 eligible zero-stock product and missing price
        var result = await proposalService.PrepareAsync(supervisor, saltHub.Name, null, null, "zero", default, maxProposals: 2);
        var proposal = Assert.Single(result.Proposals);
        Assert.Null(Assert.Single(proposal.Lines).UnitPrice);
        Assert.Null(proposal.EstimatedTotal);
        Assert.Contains(proposal.Warnings, w => w.Contains("Only 1 distinct proposal", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void SanitizeAssistantText_RemovesRawToolCallMarkup()
    {
        var raw = "Here is the summary.<tool_call>{\"name\":\"prepare_purchase_order_proposal\"}</tool_call><function=get_products>{}</function> Ready for review.";
        var cleaned = AssistantService.SanitizeAssistantText(raw);
        Assert.Equal("Here is the summary. Ready for review.", cleaned);
    }
}
