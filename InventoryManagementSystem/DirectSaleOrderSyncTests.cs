using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using InventoryManagementSystem.Business.AuditLogs.Services;
using InventoryManagementSystem.Business.SalesOrders.DTOs;
using InventoryManagementSystem.Business.SalesOrders.Services;
using InventoryManagementSystem.Business.StockMovements;
using InventoryManagementSystem.Business.StockMovements.DTOs;
using InventoryManagementSystem.Business.StockMovements.Services;
using InventoryManagementSystem.Business.Suppliers.Capabilities.Services;
using InventoryManagementSystem.Business.Suppliers.Stock.Services;
using InventoryManagementSystem.Business.Warehouses.Restrictions.Services;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace InventoryManagementSystem.IntegrationTests;

public class DirectSaleOrderSyncTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public DirectSaleOrderSyncTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task DirectCustomerSaleMovements_ResolveCustomerNoteAndPrice_AndRollbackOnInsufficientStock()
    {
        Guid warehouseId;
        Guid productWithPriceId;
        Guid productZeroPriceId;
        Guid customerId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            var suffix = Guid.NewGuid().ToString("N")[..6];
            var category = new Category { Id = Guid.NewGuid(), Name = $"Fruit-{suffix}", IsActive = true };
            var uom = new UnitOfMeasure { Id = Guid.NewGuid(), Name = $"Kg-{suffix}", Code = $"K{suffix[..3]}", IsActive = true };
            var productWithPrice = new Product
            {
                Id = Guid.NewGuid(),
                Name = $"Banana-{suffix}",
                Sku = $"BAN-{suffix}",
                CategoryId = category.Id,
                UnitOfMeasureId = uom.Id,
                SellingPrice = 3.50m,
                IsActive = true
            };
            var productZeroPrice = new Product
            {
                Id = Guid.NewGuid(),
                Name = $"ZeroPriceBanana-{suffix}",
                Sku = $"ZBAN-{suffix}",
                CategoryId = category.Id,
                UnitOfMeasureId = uom.Id,
                SellingPrice = 0m,
                IsActive = true
            };
            var supplier = new Supplier
            {
                Id = Guid.NewGuid(),
                Name = $"FreshSupplier-{suffix}",
                IsActive = true,
                CanSupplyAllCategories = true,
                CanSupplyAllBrands = true
            };
            var warehouse = new Warehouse
            {
                Id = Guid.NewGuid(),
                Name = $"Zarqa Cold Storage {suffix}",
                Code = $"ZC-{suffix[..4]}",
                IsActive = true,
                CanAcceptAllCategories = true
            };
            var customer = new Customer
            {
                Id = Guid.NewGuid(),
                Name = $"Market-{suffix}",
                Email = $"market_{suffix}@example.test",
                IsActive = true
            };

            db.AddRange(category, uom, productWithPrice, productZeroPrice, supplier, warehouse, customer,
                new SupplierProduct
                {
                    Id = Guid.NewGuid(),
                    SupplierId = supplier.Id,
                    ProductId = productZeroPrice.Id,
                    IsActive = true,
                    IsPreferred = true,
                    LastPurchasePrice = 2.25m
                },
                new StockMovement
                {
                    Id = Guid.NewGuid(),
                    WarehouseId = warehouse.Id,
                    ProductId = productWithPrice.Id,
                    Type = StockMovementType.Purchase,
                    Quantity = 100m,
                    CreatedByUserId = "seed-admin",
                    CreatedAt = DateTime.UtcNow.AddMinutes(-10)
                },
                new StockMovement
                {
                    Id = Guid.NewGuid(),
                    WarehouseId = warehouse.Id,
                    ProductId = productZeroPrice.Id,
                    Type = StockMovementType.Purchase,
                    Quantity = 40m,
                    CreatedByUserId = "seed-admin",
                    CreatedAt = DateTime.UtcNow.AddMinutes(-10)
                });
            await db.SaveChangesAsync();

            warehouseId = warehouse.Id;
            productWithPriceId = productWithPrice.Id;
            productZeroPriceId = productZeroPrice.Id;
            customerId = customer.Id;
        }

        using var admin = _factory.CreateUserClient("admin-sale-test", "Admin");

        // 1. Sale with "customerId|note" format (from StockMovementsPage) and product SellingPrice
        var sale1 = await admin.PostAsJsonAsync($"/api/warehouses/{warehouseId}/stock-movements", new RecordMovementRequest
        {
            ProductId = productWithPriceId,
            Quantity = 15m,
            Type = StockMovementType.Sale,
            ReferenceType = "Customer",
            ReferenceId = $"{customerId}|INV-101"
        });
        Assert.Equal(HttpStatusCode.Created, sale1.StatusCode);

        // 2. Sale for product with SellingPrice == 0 falls back to supplier LastPurchasePrice (2.25)
        var sale2 = await admin.PostAsJsonAsync($"/api/warehouses/{warehouseId}/stock-movements", new RecordMovementRequest
        {
            ProductId = productZeroPriceId,
            Quantity = 10m,
            Type = StockMovementType.Sale,
            ReferenceType = "Customer",
            ReferenceId = customerId.ToString()
        });
        Assert.Equal(HttpStatusCode.Created, sale2.StatusCode);

        // 3. Failed sale (insufficient stock) returns 400 and leaves stock & sales orders untouched
        var failedSale = await admin.PostAsJsonAsync($"/api/warehouses/{warehouseId}/stock-movements", new RecordMovementRequest
        {
            ProductId = productZeroPriceId,
            Quantity = 999m,
            Type = StockMovementType.Sale,
            ReferenceType = "Customer",
            ReferenceId = customerId.ToString()
        });
        Assert.Equal(HttpStatusCode.BadRequest, failedSale.StatusCode);

        // Verify stock deducted exactly once per valid sale
        Assert.Equal(85m, await admin.GetFromJsonAsync<decimal>(
            $"/api/warehouses/{warehouseId}/stock-movements/products/{productWithPriceId}/current-stock"));
        Assert.Equal(30m, await admin.GetFromJsonAsync<decimal>(
            $"/api/warehouses/{warehouseId}/stock-movements/products/{productZeroPriceId}/current-stock"));

        // Verify exactly 2 distinct SalesOrders exist for this warehouse with accurate prices & LineNumber = 1
        var orders = await admin.GetFromJsonAsync<List<SalesOrderResponse>>(
            $"/api/sales-orders?warehouseId={warehouseId}");
        Assert.NotNull(orders);
        Assert.Equal(2, orders.Count);
        Assert.Contains(orders, o =>
            o.TotalOrderedQuantity == 15m && o.TotalAmount == 52.50m
            && o.Notes != null && o.Notes.Contains("INV-101")
            && o.Lines.Single().LineNumber == 1 && o.Lines.Single().UnitPrice == 3.50m);
        Assert.Contains(orders, o =>
            o.TotalOrderedQuantity == 10m && o.TotalAmount == 22.50m
            && o.Lines.Single().LineNumber == 1 && o.Lines.Single().UnitPrice == 2.25m);
    }

    [Fact]
    public async Task DirectCustomerSale_PersistsCleanlyAgainstRealSqlServerConstraints()
    {
        var options = new DbContextOptionsBuilder<InventoryDbContext>()
            .UseSqlServer("Server=localhost;Database=InventoryManagementSystem_Agent_TestDb;Trusted_Connection=True;TrustServerCertificate=True;")
            .Options;

        await using var db = new InventoryDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var suffix = Guid.NewGuid().ToString("N")[..6];
        var category = new Category { Id = Guid.NewGuid(), Name = $"SqlFruit-{suffix}", IsActive = true };
        var uom = new UnitOfMeasure { Id = Guid.NewGuid(), Name = $"SqlKg-{suffix}", Code = $"S{suffix[..3]}", IsActive = true };
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Name = $"SqlBanana-{suffix}",
            Sku = $"SBAN-{suffix}",
            CategoryId = category.Id,
            UnitOfMeasureId = uom.Id,
            SellingPrice = 0m,
            IsActive = true
        };
        var supplier = new Supplier
        {
            Id = Guid.NewGuid(),
            Name = $"SqlSupplier-{suffix}",
            IsActive = true,
            CanSupplyAllCategories = true,
            CanSupplyAllBrands = true
        };
        var warehouse = new Warehouse
        {
            Id = Guid.NewGuid(),
            Name = $"SqlZarqa-{suffix}",
            Code = $"SZ-{suffix[..4]}",
            IsActive = true,
            CanAcceptAllCategories = true
        };
        var customer = new Customer
        {
            Id = Guid.NewGuid(),
            Name = $"SqlMarket-{suffix}",
            Email = $"sqlmarket_{suffix}@example.test",
            IsActive = true
        };
        db.AddRange(category, uom, product, supplier, warehouse, customer,
            new SupplierProduct
            {
                Id = Guid.NewGuid(),
                SupplierId = supplier.Id,
                ProductId = product.Id,
                IsActive = true,
                IsPreferred = true,
                LastPurchasePrice = 4.50m
            },
            new StockMovement
            {
                Id = Guid.NewGuid(),
                WarehouseId = warehouse.Id,
                ProductId = product.Id,
                Type = StockMovementType.Purchase,
                Quantity = 50m,
                CreatedByUserId = "sql-admin",
                CreatedAt = DateTime.UtcNow.AddMinutes(-5)
            });
        await db.SaveChangesAsync();

        var admin = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "sql-admin"), new Claim(ClaimTypes.Role, "Admin")], "Test"));
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = admin } };
        var restrictions = new WarehouseRestrictionService(db);
        var capabilities = new SupplierCapabilityService(db);
        var stock = new SupplierStockService(db, capabilities);
        var service = new StockMovementService(db, accessor, restrictions, capabilities, stock,
            new AuditLogService(db, accessor), new SalesOrderNumberGenerator());

        var result = await service.RecordMovementAsync(new RecordMovementRequest
        {
            WarehouseId = warehouse.Id,
            ProductId = product.Id,
            Quantity = 12m,
            Type = StockMovementType.Sale,
            ReferenceType = "Customer",
            ReferenceId = $"{customer.Id}|SQL-CHECK"
        });

        Assert.Equal(StockMovementOperationStatus.Success, result.Status);
        var savedOrder = await db.SalesOrders.AsNoTracking()
            .Include(o => o.SalesOrderLines)
            .SingleAsync(o => o.WarehouseId == warehouse.Id);
        Assert.Equal("Fulfilled", savedOrder.Status);
        var line = Assert.Single(savedOrder.SalesOrderLines);
        Assert.Equal(1, line.LineNumber);
        Assert.Equal(12m, line.QuantityOrdered);
        Assert.Equal(12m, line.QuantityFulfilled);
        Assert.Equal(4.50m, line.UnitPrice);
        Assert.Equal(38m, await service.GetCurrentStockAsync(warehouse.Id, product.Id));
    }
}
