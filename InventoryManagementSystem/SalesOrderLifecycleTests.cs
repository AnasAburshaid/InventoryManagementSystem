using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using InventoryManagementSystem.Business.AuditLogs.Services;
using InventoryManagementSystem.Business.SalesOrders;
using InventoryManagementSystem.Business.SalesOrders.DTOs;
using InventoryManagementSystem.Business.SalesOrders.Services;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace InventoryManagementSystem.IntegrationTests;

public class SalesOrderLifecycleTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public SalesOrderLifecycleTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SalesOrderLifecycle_TransitionsDraftConfirmedPartiallyFulfilledFulfilled_AndFiltersCorrectly()
    {
        Guid warehouseId;
        Guid productId;
        Guid customerId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            var suffix = Guid.NewGuid().ToString("N")[..6];
            var cat = new Category { Id = Guid.NewGuid(), Name = $"LCat-{suffix}", IsActive = true };
            var uom = new UnitOfMeasure { Id = Guid.NewGuid(), Name = $"LUom-{suffix}", Code = $"L{suffix[..3]}", IsActive = true };
            var product = new Product
            {
                Id = Guid.NewGuid(), Name = $"LifecycleProd-{suffix}", Sku = $"LC-{suffix}",
                CategoryId = cat.Id, UnitOfMeasureId = uom.Id, SellingPrice = 12.50m, IsActive = true
            };
            var warehouse = new Warehouse
            {
                Id = Guid.NewGuid(), Name = $"LifecycleWh-{suffix}", Code = $"LW-{suffix[..4]}",
                IsActive = true, CanAcceptAllCategories = true
            };
            var customer = new Customer
            {
                Id = Guid.NewGuid(), Name = $"LifecycleCust-{suffix}", Email = $"lc_{suffix}@example.test", IsActive = true
            };

            db.AddRange(cat, uom, product, warehouse, customer,
                new StockMovement
                {
                    Id = Guid.NewGuid(), WarehouseId = warehouse.Id, ProductId = product.Id,
                    Type = StockMovementType.Purchase, Quantity = 50m,
                    CreatedByUserId = "seed-admin", CreatedAt = DateTime.UtcNow.AddMinutes(-10)
                });
            await db.SaveChangesAsync();

            warehouseId = warehouse.Id;
            productId = product.Id;
            customerId = customer.Id;
        }

        using var admin = _factory.CreateUserClient("lifecycle-admin", "Admin");

        // 1. Create -> Draft (0 fulfilled, 0 stock deducted)
        var createResp = await admin.PostAsJsonAsync("/api/sales-orders", new CreateSalesOrderRequest
        {
            CustomerId = customerId,
            WarehouseId = warehouseId,
            Lines = [new CreateSalesOrderLineRequest { ProductId = productId, QuantityOrdered = 10m }]
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var draft = (await createResp.Content.ReadFromJsonAsync<SalesOrderResponse>())!;
        Assert.Equal(SalesOrderStatuses.Draft, draft.Status);
        var draftLine = Assert.Single(draft.Lines);
        Assert.Equal(10m, draftLine.QuantityOrdered);
        Assert.Equal(0m, draftLine.QuantityFulfilled);
        Assert.Equal(10m, draftLine.QuantityRemaining);
        Assert.Equal(12.50m, draftLine.UnitPrice);
        Assert.Equal(125.00m, draftLine.LineTotal);
        Assert.Equal(50m, await admin.GetFromJsonAsync<decimal>($"/api/warehouses/{warehouseId}/stock-movements/products/{productId}/current-stock"));

        // Verify Draft status filter
        var draftList = await admin.GetFromJsonAsync<List<SalesOrderResponse>>($"/api/sales-orders?warehouseId={warehouseId}&status=Draft");
        Assert.Contains(draftList!, o => o.Id == draft.Id);

        // 2. Confirm -> Confirmed ("Ordered") (0 fulfilled, 0 stock deducted)
        var confirmResp = await admin.PostAsync($"/api/sales-orders/{draft.Id}/confirm", null);
        Assert.Equal(HttpStatusCode.OK, confirmResp.StatusCode);
        var confirmed = (await confirmResp.Content.ReadFromJsonAsync<SalesOrderResponse>())!;
        Assert.Equal(SalesOrderStatuses.Confirmed, confirmed.Status);
        Assert.Equal(0m, confirmed.TotalFulfilledQuantity);
        Assert.Equal(50m, await admin.GetFromJsonAsync<decimal>($"/api/warehouses/{warehouseId}/stock-movements/products/{productId}/current-stock"));

        var confirmedList = await admin.GetFromJsonAsync<List<SalesOrderResponse>>($"/api/sales-orders?warehouseId={warehouseId}&status=Confirmed");
        Assert.Contains(confirmedList!, o => o.Id == draft.Id);

        // 3. Partial dispatch (4 of 10) -> PartiallyFulfilled (stock: 50 -> 46)
        var partialResp = await admin.PostAsJsonAsync($"/api/sales-orders/{draft.Id}/fulfill", new FulfillSalesOrderRequest
        {
            Items = [new FulfillSalesOrderLineItem { SalesOrderLineId = draftLine.Id, QuantityToFulfill = 4m }]
        });
        Assert.Equal(HttpStatusCode.OK, partialResp.StatusCode);
        var partial = (await partialResp.Content.ReadFromJsonAsync<SalesOrderResponse>())!;
        Assert.Equal(SalesOrderStatuses.PartiallyFulfilled, partial.Status);
        Assert.Equal(4m, partial.Lines.Single().QuantityFulfilled);
        Assert.Equal(6m, partial.Lines.Single().QuantityRemaining);
        Assert.Equal(46m, await admin.GetFromJsonAsync<decimal>($"/api/warehouses/{warehouseId}/stock-movements/products/{productId}/current-stock"));

        var partialList = await admin.GetFromJsonAsync<List<SalesOrderResponse>>($"/api/sales-orders?warehouseId={warehouseId}&status=PartiallyFulfilled");
        Assert.Contains(partialList!, o => o.Id == draft.Id);

        // 4. Over-fulfillment rejected (7 > 6 remaining)
        var overResp = await admin.PostAsJsonAsync($"/api/sales-orders/{draft.Id}/fulfill", new FulfillSalesOrderRequest
        {
            Items = [new FulfillSalesOrderLineItem { SalesOrderLineId = draftLine.Id, QuantityToFulfill = 7m }]
        });
        Assert.Equal(HttpStatusCode.BadRequest, overResp.StatusCode);
        Assert.Equal(46m, await admin.GetFromJsonAsync<decimal>($"/api/warehouses/{warehouseId}/stock-movements/products/{productId}/current-stock"));

        // 5. Final dispatch (remaining 6) -> Fulfilled (stock: 46 -> 40)
        var finalResp = await admin.PostAsJsonAsync($"/api/sales-orders/{draft.Id}/fulfill", new FulfillSalesOrderRequest
        {
            Items = [new FulfillSalesOrderLineItem { SalesOrderLineId = draftLine.Id, QuantityToFulfill = 6m }]
        });
        Assert.Equal(HttpStatusCode.OK, finalResp.StatusCode);
        var fulfilled = (await finalResp.Content.ReadFromJsonAsync<SalesOrderResponse>())!;
        Assert.Equal(SalesOrderStatuses.Fulfilled, fulfilled.Status);
        Assert.Equal(10m, fulfilled.Lines.Single().QuantityFulfilled);
        Assert.Equal(0m, fulfilled.Lines.Single().QuantityRemaining);
        Assert.Equal(40m, await admin.GetFromJsonAsync<decimal>($"/api/warehouses/{warehouseId}/stock-movements/products/{productId}/current-stock"));

        var fulfilledList = await admin.GetFromJsonAsync<List<SalesOrderResponse>>($"/api/sales-orders?warehouseId={warehouseId}&status=Fulfilled");
        Assert.Contains(fulfilledList!, o => o.Id == draft.Id);
    }

    [Fact]
    public async Task SalesOrderLifecycle_PersistsAndAcquiresSqlLockOnRealSqlServer()
    {
        var options = new DbContextOptionsBuilder<InventoryDbContext>()
            .UseSqlServer("Server=localhost;Database=InventoryManagementSystem_Agent_TestDb;Trusted_Connection=True;TrustServerCertificate=True;")
            .Options;

        await using var db = new InventoryDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var suffix = Guid.NewGuid().ToString("N")[..6];
        var cat = new Category { Id = Guid.NewGuid(), Name = $"SqlLCat-{suffix}", IsActive = true };
        var uom = new UnitOfMeasure { Id = Guid.NewGuid(), Name = $"SqlLUom-{suffix}", Code = $"Q{suffix[..3]}", IsActive = true };
        var product = new Product
        {
            Id = Guid.NewGuid(), Name = $"SqlLProd-{suffix}", Sku = $"SQ-{suffix}",
            CategoryId = cat.Id, UnitOfMeasureId = uom.Id, SellingPrice = 20.00m, IsActive = true
        };
        var warehouse = new Warehouse
        {
            Id = Guid.NewGuid(), Name = $"SqlLWh-{suffix}", Code = $"QW-{suffix[..4]}",
            IsActive = true, CanAcceptAllCategories = true
        };
        var customer = new Customer
        {
            Id = Guid.NewGuid(), Name = $"SqlLCust-{suffix}", Email = $"sqllc_{suffix}@example.test", IsActive = true
        };
        db.AddRange(cat, uom, product, warehouse, customer,
            new StockMovement
            {
                Id = Guid.NewGuid(), WarehouseId = warehouse.Id, ProductId = product.Id,
                Type = StockMovementType.Purchase, Quantity = 30m,
                CreatedByUserId = "sql-admin", CreatedAt = DateTime.UtcNow.AddMinutes(-5)
            });
        await db.SaveChangesAsync();

        var admin = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "sql-admin"), new Claim(ClaimTypes.Role, "Admin")], "Test"));
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = admin } };
        var service = new SalesOrderService(db, accessor, new SalesOrderNumberGenerator(), new AuditLogService(db, accessor));

        var created = await service.CreateAsync(new CreateSalesOrderRequest
        {
            CustomerId = customer.Id,
            WarehouseId = warehouse.Id,
            Lines = [new CreateSalesOrderLineRequest { ProductId = product.Id, QuantityOrdered = 10m }]
        });
        Assert.Equal(SalesOrderOperationStatus.Success, created.Status);
        Assert.Equal(SalesOrderStatuses.Draft, created.Data!.Status);

        var confirmed = await service.ConfirmAsync(created.Data.Id);
        Assert.Equal(SalesOrderStatuses.Confirmed, confirmed.Data!.Status);

        var lineId = confirmed.Data.Lines.Single().Id;
        var partial = await service.FulfillGoodsAsync(created.Data.Id, new FulfillSalesOrderRequest
        {
            Items = [new FulfillSalesOrderLineItem { SalesOrderLineId = lineId, QuantityToFulfill = 3m }]
        });
        Assert.Equal(SalesOrderStatuses.PartiallyFulfilled, partial.Data!.Status);

        var final = await service.FulfillGoodsAsync(created.Data.Id, new FulfillSalesOrderRequest
        {
            Items = [new FulfillSalesOrderLineItem { SalesOrderLineId = lineId, QuantityToFulfill = 7m }]
        });
        Assert.Equal(SalesOrderStatuses.Fulfilled, final.Data!.Status);
        Assert.Equal(200.00m, final.Data.TotalAmount);
    }
}
