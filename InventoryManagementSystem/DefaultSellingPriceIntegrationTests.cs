using System.Net;
using System.Net.Http.Json;
using InventoryManagementSystem.Business.Products.DTOs;
using InventoryManagementSystem.Business.SalesOrders.DTOs;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace InventoryManagementSystem.IntegrationTests;

public class DefaultSellingPriceIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public DefaultSellingPriceIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private sealed record SeedData(Guid CategoryId, Guid UomId, Guid WarehouseId, Guid CustomerId);

    private async Task<SeedData> SeedDependenciesAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();

        var category = new Category
        {
            Id = Guid.NewGuid(),
            Name = "Price Cat " + Guid.NewGuid().ToString("N")[..6],
            IsActive = true
        };
        var uom = new UnitOfMeasure
        {
            Id = Guid.NewGuid(),
            Name = "Unit " + Guid.NewGuid().ToString("N")[..4],
            Code = "P" + Guid.NewGuid().ToString("N")[..4],
            IsActive = true
        };
        var warehouse = new Warehouse
        {
            Id = Guid.NewGuid(),
            Name = "Price WH " + Guid.NewGuid().ToString("N")[..4],
            Code = "WHP-" + Guid.NewGuid().ToString("N")[..4],
            IsActive = true
        };
        var customer = new Customer
        {
            Id = Guid.NewGuid(),
            Name = "Price Customer " + Guid.NewGuid().ToString("N")[..4],
            Email = "cust." + Guid.NewGuid().ToString("N")[..6] + "@example.com",
            IsActive = true
        };

        db.Categories.Add(category);
        db.UnitOfMeasures.Add(uom);
        db.Warehouses.Add(warehouse);
        db.Customers.Add(customer);
        await db.SaveChangesAsync();

        return new SeedData(category.Id, uom.Id, warehouse.Id, customer.Id);
    }

    [Fact]
    public async Task CreateAndUpdateProduct_DefaultSellingPrice_SupportsOptionalAndPositiveValidation()
    {
        var seed = await SeedDependenciesAsync();
        var client = _factory.CreateClient();

        // 1. Create product WITH default selling price
        var createWithPrice = new CreateProductRequest
        {
            Name = "Priced Widget " + Guid.NewGuid().ToString("N")[..6],
            CategoryId = seed.CategoryId,
            UnitOfMeasureId = seed.UomId,
            ReorderThreshold = 5,
            DefaultSellingPrice = 49.95m
        };
        var resWithPrice = await client.PostAsJsonAsync("/api/products", createWithPrice);
        Assert.Equal(HttpStatusCode.Created, resWithPrice.StatusCode);
        var createdWithPrice = await resWithPrice.Content.ReadFromJsonAsync<ProductResponse>();
        Assert.NotNull(createdWithPrice);
        Assert.Equal(49.95m, createdWithPrice!.DefaultSellingPrice);

        // Invalid default selling price (<= 0) is rejected
        var invalidCreate = new CreateProductRequest
        {
            Name = "Invalid Price Widget " + Guid.NewGuid().ToString("N")[..6],
            CategoryId = seed.CategoryId,
            UnitOfMeasureId = seed.UomId,
            ReorderThreshold = 5,
            DefaultSellingPrice = 0m
        };
        var invalidRes = await client.PostAsJsonAsync("/api/products", invalidCreate);
        Assert.Equal(HttpStatusCode.BadRequest, invalidRes.StatusCode);

        // 2. Create product WITHOUT default selling price
        var createWithoutPrice = new CreateProductRequest
        {
            Name = "Unpriced Widget " + Guid.NewGuid().ToString("N")[..6],
            CategoryId = seed.CategoryId,
            UnitOfMeasureId = seed.UomId,
            ReorderThreshold = 5,
            DefaultSellingPrice = null
        };
        var resWithoutPrice = await client.PostAsJsonAsync("/api/products", createWithoutPrice);
        Assert.Equal(HttpStatusCode.Created, resWithoutPrice.StatusCode);
        var createdWithoutPrice = await resWithoutPrice.Content.ReadFromJsonAsync<ProductResponse>();
        Assert.NotNull(createdWithoutPrice);
        Assert.Null(createdWithoutPrice!.DefaultSellingPrice);

        // 3. Update default selling price
        var updateReq = new UpdateProductRequest
        {
            Name = createdWithoutPrice.Name,
            CategoryId = seed.CategoryId,
            UnitOfMeasureId = seed.UomId,
            ReorderThreshold = 8,
            DefaultSellingPrice = 75.50m
        };
        var updateRes = await client.PutAsJsonAsync($"/api/products/{createdWithoutPrice.Id}", updateReq);
        Assert.Equal(HttpStatusCode.OK, updateRes.StatusCode);
        var updated = await updateRes.Content.ReadFromJsonAsync<ProductResponse>();
        Assert.NotNull(updated);
        Assert.Equal(75.50m, updated!.DefaultSellingPrice);
    }

    [Fact]
    public async Task SalesOrder_UsesDefaultSellingPrice_AllowsOverride_RequiresManualPriceWhenMissing_AndPreservesHistoricalPrices()
    {
        var seed = await SeedDependenciesAsync();
        var client = _factory.CreateClient();

        // Create product with default price 120.00
        var pricedRes = await client.PostAsJsonAsync("/api/products", new CreateProductRequest
        {
            Name = "SO Priced Item " + Guid.NewGuid().ToString("N")[..6],
            CategoryId = seed.CategoryId,
            UnitOfMeasureId = seed.UomId,
            ReorderThreshold = 5,
            DefaultSellingPrice = 120.00m
        });
        pricedRes.EnsureSuccessStatusCode();
        var pricedProduct = (await pricedRes.Content.ReadFromJsonAsync<ProductResponse>())!;

        // Create product without default price
        var unpricedRes = await client.PostAsJsonAsync("/api/products", new CreateProductRequest
        {
            Name = "SO Unpriced Item " + Guid.NewGuid().ToString("N")[..6],
            CategoryId = seed.CategoryId,
            UnitOfMeasureId = seed.UomId,
            ReorderThreshold = 5,
            DefaultSellingPrice = null
        });
        unpricedRes.EnsureSuccessStatusCode();
        var unpricedProduct = (await unpricedRes.Content.ReadFromJsonAsync<ProductResponse>())!;

        // 4. Sales Order automatically uses product's DefaultSellingPrice when unitPrice is omitted
        var autoSoRes = await client.PostAsJsonAsync("/api/sales-orders", new CreateSalesOrderRequest
        {
            CustomerId = seed.CustomerId,
            WarehouseId = seed.WarehouseId,
            Lines = new List<CreateSalesOrderLineRequest>
            {
                new() { ProductId = pricedProduct.Id, QuantityOrdered = 2, UnitPrice = null }
            }
        });
        Assert.Equal(HttpStatusCode.Created, autoSoRes.StatusCode);
        var autoSo = (await autoSoRes.Content.ReadFromJsonAsync<SalesOrderResponse>())!;
        Assert.Single(autoSo.Lines);
        Assert.Equal(120.00m, autoSo.Lines.First().UnitPrice);

        // 5. Manual price override
        var overrideSoRes = await client.PostAsJsonAsync("/api/sales-orders", new CreateSalesOrderRequest
        {
            CustomerId = seed.CustomerId,
            WarehouseId = seed.WarehouseId,
            Lines = new List<CreateSalesOrderLineRequest>
            {
                new() { ProductId = pricedProduct.Id, QuantityOrdered = 3, UnitPrice = 99.50m }
            }
        });
        Assert.Equal(HttpStatusCode.Created, overrideSoRes.StatusCode);
        var overrideSo = (await overrideSoRes.Content.ReadFromJsonAsync<SalesOrderResponse>())!;
        Assert.Equal(99.50m, overrideSo.Lines.First().UnitPrice);

        // 6a. Sales Order without unitPrice for unpriced product is rejected
        var missingPriceRes = await client.PostAsJsonAsync("/api/sales-orders", new CreateSalesOrderRequest
        {
            CustomerId = seed.CustomerId,
            WarehouseId = seed.WarehouseId,
            Lines = new List<CreateSalesOrderLineRequest>
            {
                new() { ProductId = unpricedProduct.Id, QuantityOrdered = 1, UnitPrice = null }
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, missingPriceRes.StatusCode);

        // 6b. Sales Order WITH manual unitPrice for unpriced product succeeds
        var manualUnpricedRes = await client.PostAsJsonAsync("/api/sales-orders", new CreateSalesOrderRequest
        {
            CustomerId = seed.CustomerId,
            WarehouseId = seed.WarehouseId,
            Lines = new List<CreateSalesOrderLineRequest>
            {
                new() { ProductId = unpricedProduct.Id, QuantityOrdered = 2, UnitPrice = 35.00m }
            }
        });
        Assert.Equal(HttpStatusCode.Created, manualUnpricedRes.StatusCode);
        var manualUnpricedSo = (await manualUnpricedRes.Content.ReadFromJsonAsync<SalesOrderResponse>())!;
        Assert.Equal(35.00m, manualUnpricedSo.Lines.First().UnitPrice);

        // 7. Updating product's DefaultSellingPrice must NOT alter existing Sales Orders
        var updatePriceRes = await client.PutAsJsonAsync($"/api/products/{pricedProduct.Id}", new UpdateProductRequest
        {
            Name = pricedProduct.Name,
            CategoryId = seed.CategoryId,
            UnitOfMeasureId = seed.UomId,
            ReorderThreshold = 5,
            DefaultSellingPrice = 200.00m
        });
        Assert.Equal(HttpStatusCode.OK, updatePriceRes.StatusCode);

        var fetchedAutoSo = await client.GetFromJsonAsync<SalesOrderResponse>($"/api/sales-orders/{autoSo.Id}");
        var fetchedOverrideSo = await client.GetFromJsonAsync<SalesOrderResponse>($"/api/sales-orders/{overrideSo.Id}");
        Assert.NotNull(fetchedAutoSo);
        Assert.NotNull(fetchedOverrideSo);
        Assert.Equal(120.00m, fetchedAutoSo!.Lines.First().UnitPrice);
        Assert.Equal(99.50m, fetchedOverrideSo!.Lines.First().UnitPrice);
    }
}
