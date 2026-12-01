using System.Security.Claims;
using System.Text.Json;
using InventoryManagementSystem.Business.Assistant.Security;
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
using Xunit;

namespace InventoryManagementSystem.IntegrationTests;

public class AgentProposalQuantityTests
{
    private static InventoryDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<InventoryDbContext>()
            .UseInMemoryDatabase("ProposalQty_" + Guid.NewGuid().ToString("N"))
            .Options);

    [Fact]
    public async Task ProposalSuggestsPositiveIntegerQuantity_WhenZeroStockOrRequestedQuantityProvided()
    {
        await using var db = CreateDb();
        var category = new Category { Id = Guid.NewGuid(), Name = "Electronics", IsActive = true };
        var unit = new UnitOfMeasure { Id = Guid.NewGuid(), Name = "Piece", Code = "pcs", IsActive = true };
        var productNoSettings = new Product
        {
            Id = Guid.NewGuid(), Sku = "SKU-NOSET", Name = "USB Cable",
            CategoryId = category.Id, UnitOfMeasureId = unit.Id, IsActive = true
        };
        var warehouse = new Warehouse
        {
            Id = Guid.NewGuid(), Name = "Amman Central DC", Code = "WH-CENTRAL",
            IsActive = true, CanAcceptAllCategories = true
        };
        var supplier = new Supplier
        {
            Id = Guid.NewGuid(), Name = "Tech Source", IsActive = true,
            CanSupplyAllCategories = true, CanSupplyAllBrands = true
        };
        db.AddRange(category, unit, productNoSettings, warehouse, supplier,
            new SupplierProduct
            {
                Id = Guid.NewGuid(), SupplierId = supplier.Id, ProductId = productNoSettings.Id,
                IsActive = true, IsPreferred = true, LastPurchasePrice = 5m, LeadTimeDays = 2
            });
        await db.SaveChangesAsync();

        var admin = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "admin-1"), new Claim(ClaimTypes.Role, "Admin")], "Test"));
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = admin } };
        var restrictions = new WarehouseRestrictionService(db);
        var capabilities = new SupplierCapabilityService(db);
        var stock = new SupplierStockService(db, capabilities);
        var orders = new PurchaseOrderService(db, accessor, new PurchaseOrderNumberGenerator(),
            capabilities, stock, restrictions, new AuditLogService(db, accessor));
        var planner = new PurchaseOrderProposalPlanner(db, new WarehouseAccess(db), restrictions, capabilities, stock);
        var service = new PurchaseOrderProposalService(db, planner, orders, new EphemeralDataProtectionProvider(), TimeProvider.System);
        var tool = new PreparePurchaseOrderProposalTool(service);

        // 1. Out-of-stock item with no replenishment settings defaults to 1 (not null/0)
        var zeroContext = new AssistantSecurityContext { Principal = admin, IsAdmin = true };
        await tool.ExecuteAsync(JsonSerializer.SerializeToElement(new
        {
            warehouse = warehouse.Code,
            product = productNoSettings.Sku,
            stock_criterion = "zero"
        }), zeroContext);
        var zeroProposal = Assert.Single(zeroContext.PurchaseOrderProposals);
        Assert.Equal(1m, Assert.Single(zeroProposal.Lines).Quantity);

        // 2. Requested item with explicit integer quantity uses that integer quantity
        var requestedContext = new AssistantSecurityContext { Principal = admin, IsAdmin = true };
        await tool.ExecuteAsync(JsonSerializer.SerializeToElement(new
        {
            warehouse = warehouse.Code,
            product = productNoSettings.Sku,
            quantity = 12,
            stock_criterion = "requested"
        }), requestedContext);
        var requestedProposal = Assert.Single(requestedContext.PurchaseOrderProposals);
        Assert.Equal(12m, Assert.Single(requestedProposal.Lines).Quantity);
    }
}
