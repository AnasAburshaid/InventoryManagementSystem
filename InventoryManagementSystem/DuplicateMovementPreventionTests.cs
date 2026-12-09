using System.Net;
using System.Net.Http.Json;
using InventoryManagementSystem.Business.PurchaseOrders.DTOs;
using InventoryManagementSystem.Business.SalesOrders.DTOs;
using InventoryManagementSystem.Business.StockMovements.DTOs;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace InventoryManagementSystem.IntegrationTests;

public class DuplicateMovementPreventionTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public DuplicateMovementPreventionTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private sealed record TestSeed(
        Guid ProductId,
        Guid WarehouseId,
        Guid SupplierId,
        Guid CustomerId);

    private async Task<TestSeed> SeedAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();

        var category = new Category
        {
            Id = Guid.NewGuid(),
            Name = "DupCat " + Guid.NewGuid().ToString("N")[..6],
            IsActive = true
        };
        var uom = new UnitOfMeasure
        {
            Id = Guid.NewGuid(),
            Name = "Piece",
            Code = "D" + Guid.NewGuid().ToString("N")[..4],
            IsActive = true
        };
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Name = "DupGuard Product " + Guid.NewGuid().ToString("N")[..5],
            Sku = "DUP-" + Guid.NewGuid().ToString("N")[..6],
            CategoryId = category.Id,
            UnitOfMeasureId = uom.Id,
            SellingPrice = 30m,
            DefaultSellingPrice = 30m,
            IsActive = true
        };
        var warehouse = new Warehouse
        {
            Id = Guid.NewGuid(),
            Name = "DupGuard WH " + Guid.NewGuid().ToString("N")[..4],
            Code = "WHD-" + Guid.NewGuid().ToString("N")[..4],
            IsActive = true
        };
        var supplier = new Supplier
        {
            Id = Guid.NewGuid(),
            Name = "DupGuard Supplier " + Guid.NewGuid().ToString("N")[..4],
            CanSupplyAllCategories = true,
            CanSupplyAllBrands = true,
            IsActive = true
        };
        var customer = new Customer
        {
            Id = Guid.NewGuid(),
            Name = "DupGuard Customer " + Guid.NewGuid().ToString("N")[..4],
            Email = "dup." + Guid.NewGuid().ToString("N")[..6] + "@example.com",
            IsActive = true
        };

        db.Categories.Add(category);
        db.UnitOfMeasures.Add(uom);
        db.Products.Add(product);
        db.Warehouses.Add(warehouse);
        db.Suppliers.Add(supplier);
        db.Customers.Add(customer);
        db.SupplierProducts.Add(new SupplierProduct
        {
            Id = Guid.NewGuid(),
            SupplierId = supplier.Id,
            ProductId = product.Id,
            LastPurchasePrice = 15m,
            IsActive = true,
            IsPreferred = true
        });

        await db.SaveChangesAsync();
        return new TestSeed(product.Id, warehouse.Id, supplier.Id, customer.Id);
    }

    [Fact]
    public async Task GoodsReceiptRetry_AndDirectOrderReference_DoNotCreateDuplicateMovements_WhileLegitimateDirectMovementsSucceed()
    {
        var seed = await SeedAsync();
        var client = _factory.CreateClient();

        // 1. Create & submit PO for 10 units
        var poRes = await client.PostAsJsonAsync("/api/purchase-orders", new CreatePurchaseOrderRequest
        {
            SupplierId = seed.SupplierId,
            WarehouseId = seed.WarehouseId,
            Lines = [new CreatePurchaseOrderLineRequest { ProductId = seed.ProductId, QuantityOrdered = 10m, UnitCost = 15m }]
        });
        Assert.Equal(HttpStatusCode.Created, poRes.StatusCode);
        var po = (await poRes.Content.ReadFromJsonAsync<PurchaseOrderResponse>())!;
        var poLineId = po.Lines.First().Id;

        var submitRes = await client.PostAsync($"/api/purchase-orders/{po.Id}/submit", null);
        Assert.Equal(HttpStatusCode.OK, submitRes.StatusCode);

        // 2. Receive 4 units with idempotency ReceiptReferenceId, then replay the exact same request
        var receiptRef = "GR-RETRY-" + Guid.NewGuid().ToString("N")[..8];
        var receiveReq = new ReceivePurchaseOrderRequest
        {
            ReceiptReferenceId = receiptRef,
            Items = [new ReceivePurchaseOrderLineItem { PurchaseOrderLineId = poLineId, QuantityToReceive = 4m }]
        };
        var firstReceive = await client.PostAsJsonAsync($"/api/purchase-orders/{po.Id}/receive", receiveReq);
        Assert.Equal(HttpStatusCode.OK, firstReceive.StatusCode);

        var replayReceive = await client.PostAsJsonAsync($"/api/purchase-orders/{po.Id}/receive", receiveReq);
        Assert.Equal(HttpStatusCode.BadRequest, replayReceive.StatusCode);

        // 3. Direct StockMovement pretending to be GoodsReceipt / PurchaseOrder / SalesOrder must be rejected
        foreach (var blockedRefType in new[] { "GoodsReceipt", "PurchaseOrder", "SalesOrder" })
        {
            var blockedReq = new RecordMovementRequest
            {
                ProductId = seed.ProductId,
                WarehouseId = seed.WarehouseId,
                Quantity = 4m,
                Type = blockedRefType == "SalesOrder" ? StockMovementType.Sale : StockMovementType.Purchase,
                ReferenceType = blockedRefType,
                ReferenceId = "DUP-TEST-REF"
            };
            var blockedRes = await client.PostAsJsonAsync($"/api/warehouses/{seed.WarehouseId}/stock-movements", blockedReq);
            Assert.Equal(HttpStatusCode.BadRequest, blockedRes.StatusCode);
        }

        // 4. Fulfill a Sales Order of 2 units, then try to fulfill again -> rejected
        var soRes = await client.PostAsJsonAsync("/api/sales-orders", new CreateSalesOrderRequest
        {
            CustomerId = seed.CustomerId,
            WarehouseId = seed.WarehouseId,
            Lines = [new CreateSalesOrderLineRequest { ProductId = seed.ProductId, QuantityOrdered = 2m, UnitPrice = 30m }]
        });
        Assert.Equal(HttpStatusCode.Created, soRes.StatusCode);
        var so = (await soRes.Content.ReadFromJsonAsync<SalesOrderResponse>())!;
        var soLineId = so.Lines.First().Id;

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/sales-orders/{so.Id}/confirm", null)).StatusCode);

        var fulfillReq = new FulfillSalesOrderRequest
        {
            Items = [new FulfillSalesOrderLineItem { SalesOrderLineId = soLineId, QuantityToFulfill = 2m }]
        };
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/sales-orders/{so.Id}/fulfill", fulfillReq)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"/api/sales-orders/{so.Id}/fulfill", fulfillReq)).StatusCode);

        // 5. Legitimate Direct Purchase and Direct Sale still succeed
        var directPurchaseRes = await client.PostAsJsonAsync($"/api/warehouses/{seed.WarehouseId}/stock-movements", new RecordMovementRequest
        {
            ProductId = seed.ProductId,
            WarehouseId = seed.WarehouseId,
            Quantity = 5m,
            Type = StockMovementType.Purchase,
            SupplierId = seed.SupplierId,
            ReferenceType = "Supplier",
            ReferenceId = seed.SupplierId.ToString(),
            UnitPrice = 15m
        });
        Assert.Equal(HttpStatusCode.Created, directPurchaseRes.StatusCode);

        var directSaleRes = await client.PostAsJsonAsync($"/api/warehouses/{seed.WarehouseId}/stock-movements", new RecordMovementRequest
        {
            ProductId = seed.ProductId,
            WarehouseId = seed.WarehouseId,
            Quantity = 1m,
            Type = StockMovementType.Sale,
            ReferenceType = "Customer",
            ReferenceId = seed.CustomerId.ToString(),
            UnitPrice = 30m
        });
        Assert.Equal(HttpStatusCode.Created, directSaleRes.StatusCode);

        // Verify exact stock balance: +4 (PO) -2 (SO) +5 (Direct Purchase) -1 (Direct Sale) = 6
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        var movements = await db.StockMovements.AsNoTracking()
            .Where(m => m.WarehouseId == seed.WarehouseId && m.ProductId == seed.ProductId)
            .ToListAsync();

        Assert.Equal(4, movements.Count);
        decimal netStock = movements.Sum(m => m.Type == StockMovementType.Purchase ? m.Quantity : -m.Quantity);
        Assert.Equal(6m, netStock);
    }

    [Fact]
    public async Task PartialSalesOrderFulfillment_IsIdempotentOnRetry_AllowsRetryAfterFailure_AndAllowsSubsequentPartialFulfillment()
    {
        var seed = await SeedAsync();
        var client = _factory.CreateClient();

        // Stock 10 units via legitimate direct purchase
        var stockRes = await client.PostAsJsonAsync($"/api/warehouses/{seed.WarehouseId}/stock-movements", new RecordMovementRequest
        {
            ProductId = seed.ProductId,
            WarehouseId = seed.WarehouseId,
            Quantity = 10m,
            Type = StockMovementType.Purchase,
            SupplierId = seed.SupplierId,
            ReferenceType = "Supplier",
            ReferenceId = seed.SupplierId.ToString(),
            UnitPrice = 15m
        });
        Assert.Equal(HttpStatusCode.Created, stockRes.StatusCode);

        // Create & confirm SO for 10 units
        var soRes = await client.PostAsJsonAsync("/api/sales-orders", new CreateSalesOrderRequest
        {
            CustomerId = seed.CustomerId,
            WarehouseId = seed.WarehouseId,
            Lines = [new CreateSalesOrderLineRequest { ProductId = seed.ProductId, QuantityOrdered = 10m, UnitPrice = 30m }]
        });
        Assert.Equal(HttpStatusCode.Created, soRes.StatusCode);
        var so = (await soRes.Content.ReadFromJsonAsync<SalesOrderResponse>())!;
        var soLineId = so.Lines.First().Id;
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/sales-orders/{so.Id}/confirm", null)).StatusCode);

        // 1. Partial fulfillment of 3 units with FulfillmentReferenceId
        var ref1 = "SO-PART-1-" + Guid.NewGuid().ToString("N")[..6];
        var partial1 = new FulfillSalesOrderRequest
        {
            FulfillmentReferenceId = ref1,
            Items = [new FulfillSalesOrderLineItem { SalesOrderLineId = soLineId, QuantityToFulfill = 3m }]
        };
        var ok1 = await client.PostAsJsonAsync($"/api/sales-orders/{so.Id}/fulfill", partial1);
        Assert.Equal(HttpStatusCode.OK, ok1.StatusCode);

        // 2. Retry exact same partial fulfillment -> rejected (400), no duplicate movement
        var replay1 = await client.PostAsJsonAsync($"/api/sales-orders/{so.Id}/fulfill", partial1);
        Assert.Equal(HttpStatusCode.BadRequest, replay1.StatusCode);

        // 3. Failed partial fulfillment (over-fulfillment 99 units) with ref2 -> 400
        var ref2 = "SO-PART-2-" + Guid.NewGuid().ToString("N")[..6];
        var failedReq = new FulfillSalesOrderRequest
        {
            FulfillmentReferenceId = ref2,
            Items = [new FulfillSalesOrderLineItem { SalesOrderLineId = soLineId, QuantityToFulfill = 99m }]
        };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"/api/sales-orders/{so.Id}/fulfill", failedReq)).StatusCode);

        // 4. Retry with SAME ref2 and valid quantity 4 -> 200 OK (failed request did not poison ref2)
        var validRetry2 = new FulfillSalesOrderRequest
        {
            FulfillmentReferenceId = ref2,
            Items = [new FulfillSalesOrderLineItem { SalesOrderLineId = soLineId, QuantityToFulfill = 4m }]
        };
        var ok2 = await client.PostAsJsonAsync($"/api/sales-orders/{so.Id}/fulfill", validRetry2);
        Assert.Equal(HttpStatusCode.OK, ok2.StatusCode);
        var updatedSo = (await ok2.Content.ReadFromJsonAsync<SalesOrderResponse>())!;
        Assert.Equal(7m, updatedSo.Lines.First().QuantityFulfilled);
        Assert.Equal("PartiallyFulfilled", updatedSo.Status);

        // Verify exactly 2 SalesOrder StockMovements exist (3 + 4 = 7)
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        var soMovements = await db.StockMovements.AsNoTracking()
            .Where(m => m.WarehouseId == seed.WarehouseId && m.ProductId == seed.ProductId && m.Type == StockMovementType.Sale)
            .ToListAsync();
        Assert.Equal(2, soMovements.Count);
        Assert.Equal(7m, soMovements.Sum(m => m.Quantity));
    }
}
