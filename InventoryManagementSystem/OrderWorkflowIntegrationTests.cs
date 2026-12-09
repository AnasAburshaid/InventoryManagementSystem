using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagementSystem.Business.PurchaseOrders;
using InventoryManagementSystem.Business.PurchaseOrders.DTOs;
using InventoryManagementSystem.Business.SalesOrders;
using InventoryManagementSystem.Business.SalesOrders.DTOs;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace InventoryManagementSystem.IntegrationTests;

public class OrderWorkflowIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public OrderWorkflowIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private record TestOrderEnvironment(
        Guid ProductId,
        Guid WarehouseId,
        Guid SupplierId,
        Guid CustomerId);

    private async Task<TestOrderEnvironment> SeedEnvironmentAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();

        var catId = Guid.NewGuid();
        db.Categories.Add(new Category { Id = catId, Name = "Workflow Category " + Guid.NewGuid().ToString("N")[..6], IsActive = true });

        var uomId = Guid.NewGuid();
        db.UnitOfMeasures.Add(new UnitOfMeasure { Id = uomId, Name = "Piece", Code = "u" + Guid.NewGuid().ToString("N")[..4], IsActive = true });

        var prodId = Guid.NewGuid();
        db.Products.Add(new Product
        {
            Id = prodId,
            Name = "Workflow Test Product",
            Sku = "WF-" + Guid.NewGuid().ToString("N")[..6],
            CategoryId = catId,
            UnitOfMeasureId = uomId,
            IsActive = true
        });

        var whId = Guid.NewGuid();
        db.Warehouses.Add(new Warehouse
        {
            Id = whId,
            Name = "Workflow Central Warehouse",
            Code = "WHW-" + Guid.NewGuid().ToString("N")[..4],
            Address = "Industrial Park St",
            IsActive = true,
            CanAcceptAllCategories = true
        });

        var supId = Guid.NewGuid();
        db.Suppliers.Add(new Supplier
        {
            Id = supId,
            Name = "Global Tech Supplier " + Guid.NewGuid().ToString("N")[..4],
            Email = "supplier@global.com",
            IsActive = true,
            CanSupplyAllCategories = true,
            CanSupplyAllBrands = true
        });

        db.SupplierProducts.Add(new SupplierProduct
        {
            Id = Guid.NewGuid(),
            SupplierId = supId,
            ProductId = prodId,
            SupplierProductCode = "SUP-SKU-" + Guid.NewGuid().ToString("N")[..4],
            LastPurchasePrice = 120m,
            IsActive = true
        });

        var custId = Guid.NewGuid();
        db.Customers.Add(new Customer
        {
            Id = custId,
            Name = "Acme Retail Client",
            Email = "client@acme.com",
            IsActive = true
        });

        await db.SaveChangesAsync();
        return new TestOrderEnvironment(prodId, whId, supId, custId);
    }

    [Theory]
    [InlineData("purchase", "submit", "receive")]
    [InlineData("sales", "confirm", "fulfill")]
    public async Task OrdersAndLinesRespectWarehouseAssignments(string kind, string advance, string complete)
    {
        var assigned = await SeedEnvironmentAsync();
        var other = await SeedEnvironmentAsync();
        var employeeId = Guid.NewGuid().ToString();
        var supervisorId = Guid.NewGuid().ToString();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        var employeeAssignment = new WarehouseAssignment
        {
            Id = Guid.NewGuid(),
            UserId = employeeId,
            WarehouseId = assigned.WarehouseId,
            Role = WarehouseAssignmentRole.Employee,
            IsActive = true
        };
        db.WarehouseAssignments.AddRange(employeeAssignment, new WarehouseAssignment
        {
            Id = Guid.NewGuid(),
            UserId = supervisorId,
            WarehouseId = assigned.WarehouseId,
            Role = WarehouseAssignmentRole.Supervisor,
            IsActive = true
        });
        if (kind == "sales")
        {
            db.StockMovements.Add(new StockMovement
            {
                Id = Guid.NewGuid(),
                WarehouseId = other.WarehouseId,
                ProductId = other.ProductId,
                Quantity = 5m,
                Type = StockMovementType.Purchase,
                CreatedByUserId = TestAuthHandler.DefaultUserId,
                CreatedAt = DateTime.UtcNow
            });
        }
        await db.SaveChangesAsync();

        using var employee = _factory.CreateUserClient(employeeId);
        using var supervisor = _factory.CreateUserClient(supervisorId);
        using var admin = _factory.CreateClient();
        var orderRoute = $"/api/{kind}-orders";
        var lineRoute = $"/api/{kind}-order-lines";

        static object CreateRequest(TestOrderEnvironment environment) => new
        {
            environment.WarehouseId,
            environment.SupplierId,
            environment.CustomerId,
            Lines = new[] { new { environment.ProductId, QuantityOrdered = 5, UnitCost = 120, UnitPrice = 120 } }
        };

        using var createdLocal = await supervisor.PostAsJsonAsync(orderRoute, CreateRequest(assigned));
        using var createdOther = await admin.PostAsJsonAsync(orderRoute, CreateRequest(other));
        Assert.Equal(HttpStatusCode.Created, createdLocal.StatusCode);
        Assert.Equal(HttpStatusCode.Created, createdOther.StatusCode);

        var localOrder = await createdLocal.Content.ReadFromJsonAsync<JsonElement>();
        var otherOrder = await createdOther.Content.ReadFromJsonAsync<JsonElement>();
        var localId = localOrder.GetProperty("id").GetGuid();
        var otherId = otherOrder.GetProperty("id").GetGuid();
        var localLineId = localOrder.GetProperty("lines")[0].GetProperty("id").GetGuid();
        var otherLineId = otherOrder.GetProperty("lines")[0].GetProperty("id").GetGuid();
        var localNumber = localOrder.GetProperty(kind == "purchase" ? "purchaseOrderNumber" : "salesOrderNumber").GetString();
        var otherNumber = otherOrder.GetProperty(kind == "purchase" ? "purchaseOrderNumber" : "salesOrderNumber").GetString();

        var employeeOrders = await employee.GetFromJsonAsync<JsonElement>(orderRoute);
        Assert.Equal(localId, Assert.Single(employeeOrders.EnumerateArray()).GetProperty("id").GetGuid());
        var adminOrders = await admin.GetFromJsonAsync<JsonElement>(orderRoute);
        Assert.Contains(adminOrders.EnumerateArray(), order => order.GetProperty("id").GetGuid() == otherId);
        Assert.Equal(HttpStatusCode.OK, (await employee.GetAsync($"{orderRoute}/by-number/{localNumber}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await employee.GetAsync($"{lineRoute}/by-order/{localId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await employee.GetAsync($"{lineRoute}/{localLineId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await employee.GetAsync($"{orderRoute}?warehouseId={other.WarehouseId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await supervisor.GetAsync($"{orderRoute}/{otherId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await supervisor.GetAsync($"{orderRoute}/by-number/{otherNumber}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await supervisor.GetAsync($"{orderRoute}/{otherId}/lines")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await supervisor.GetAsync($"{lineRoute}/{otherLineId}")).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await employee.PostAsJsonAsync(orderRoute, CreateRequest(assigned))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await supervisor.PostAsJsonAsync(orderRoute, CreateRequest(other))).StatusCode);
        var localRecords = await admin.GetFromJsonAsync<JsonElement>($"{orderRoute}?warehouseId={assigned.WarehouseId}");
        var otherRecords = await admin.GetFromJsonAsync<JsonElement>($"{orderRoute}?warehouseId={other.WarehouseId}");
        Assert.Single(localRecords.EnumerateArray());
        Assert.Single(otherRecords.EnumerateArray());

        var lineUpdate = new { QuantityOrdered = 4, UnitCost = 120, UnitPrice = 120 };
        Assert.Equal(HttpStatusCode.Forbidden, (await employee.PutAsJsonAsync($"{lineRoute}/{localLineId}", lineUpdate)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await supervisor.PutAsJsonAsync($"{lineRoute}/{otherLineId}", lineUpdate)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await supervisor.DeleteAsync($"{orderRoute}/{otherId}")).StatusCode);
        var unchangedLine = await admin.GetFromJsonAsync<JsonElement>($"{lineRoute}/{otherLineId}");
        Assert.Equal(5m, unchangedLine.GetProperty("quantityOrdered").GetDecimal());
        var unchangedLocalLine = await admin.GetFromJsonAsync<JsonElement>($"{lineRoute}/{localLineId}");
        Assert.Equal(5m, unchangedLocalLine.GetProperty("quantityOrdered").GetDecimal());
        Assert.Equal(HttpStatusCode.OK, (await supervisor.PutAsJsonAsync($"{lineRoute}/{localLineId}", lineUpdate)).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await employee.PostAsync($"{orderRoute}/{localId}/{advance}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await supervisor.PostAsync($"{orderRoute}/{localId}/{advance}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{orderRoute}/{otherId}/{advance}", null)).StatusCode);
        var completion = new
        {
            Items = new[]
            {
                new { PurchaseOrderLineId = otherLineId, SalesOrderLineId = otherLineId, QuantityToReceive = 2, QuantityToFulfill = 2 }
            }
        };
        Assert.Equal(HttpStatusCode.NotFound, (await supervisor.PostAsJsonAsync($"{orderRoute}/{otherId}/{complete}", completion)).StatusCode);
        var advancedOrder = await admin.GetFromJsonAsync<JsonElement>($"{orderRoute}/{otherId}");
        Assert.Equal(kind == "purchase" ? PurchaseOrderStatuses.Ordered : SalesOrderStatuses.Confirmed,
            advancedOrder.GetProperty("status").GetString());
        Assert.Equal(0m, advancedOrder.GetProperty("lines")[0]
            .GetProperty(kind == "purchase" ? "quantityReceived" : "quantityFulfilled").GetDecimal());
        Assert.Equal(kind == "purchase" ? 0 : 1,
            await db.StockMovements.CountAsync(movement => movement.WarehouseId == other.WarehouseId));

        employeeAssignment.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Empty((await employee.GetFromJsonAsync<JsonElement>(orderRoute)).EnumerateArray());

        var warehouse = await db.Warehouses.SingleAsync(candidate => candidate.Id == assigned.WarehouseId);
        warehouse.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await supervisor.GetAsync($"{orderRoute}/{localId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"{orderRoute}/{localId}")).StatusCode);
    }

    #region Purchase Order Lifecycle Tests

    [Fact]
    public async Task PurchaseOrder_FullLifecycle_FromDraftToReceived()
    {
        // 1. ARRANGE
        var env = await SeedEnvironmentAsync();
        var client = _factory.CreateClient();

        // 2. CREATE PURCHASE ORDER (Starts in Draft)
        var createRequest = new CreatePurchaseOrderRequest
        {
            SupplierId = env.SupplierId,
            WarehouseId = env.WarehouseId,
            OrderDate = DateTime.UtcNow,
            ExpectedDeliveryDate = DateTime.UtcNow.AddDays(7),
            Lines = new List<CreatePurchaseOrderLineRequest>
            {
                new CreatePurchaseOrderLineRequest
                {
                    ProductId = env.ProductId,
                    QuantityOrdered = 50m,
                    UnitCost = 120m
                }
            }
        };

        var createResponse = await client.PostAsJsonAsync("/api/purchase-orders", createRequest);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var po = await createResponse.Content.ReadFromJsonAsync<PurchaseOrderResponse>();
        Assert.NotNull(po);
        Assert.Equal(PurchaseOrderStatuses.Draft, po.Status);
        Assert.Single(po.Lines);
        var lineId = po.Lines.First().Id;

        // 3. ATTEMPT RECEIVING WHILE STILL IN DRAFT -> MUST FAIL
        var earlyReceiveResponse = await client.PostAsJsonAsync($"/api/purchase-orders/{po.Id}/receive", new ReceivePurchaseOrderRequest
        {
            Items = new List<ReceivePurchaseOrderLineItem>
            {
                new ReceivePurchaseOrderLineItem { PurchaseOrderLineId = lineId, QuantityToReceive = 20m }
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, earlyReceiveResponse.StatusCode);

        // 4. SUBMIT PURCHASE ORDER -> Transitions to 'Ordered'
        var submitResponse = await client.PostAsync($"/api/purchase-orders/{po.Id}/submit", null);
        Assert.Equal(HttpStatusCode.OK, submitResponse.StatusCode);
        var submittedPo = await submitResponse.Content.ReadFromJsonAsync<PurchaseOrderResponse>();
        Assert.NotNull(submittedPo);
        Assert.Equal(PurchaseOrderStatuses.Ordered, submittedPo.Status);

        // 5. ATTEMPT OVER-RECEIPT (e.g. 60 units when only 50 were ordered) -> MUST FAIL
        var overReceiptResponse = await client.PostAsJsonAsync($"/api/purchase-orders/{po.Id}/receive", new ReceivePurchaseOrderRequest
        {
            Items = new List<ReceivePurchaseOrderLineItem>
            {
                new ReceivePurchaseOrderLineItem { PurchaseOrderLineId = lineId, QuantityToReceive = 60m }
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, overReceiptResponse.StatusCode);

        // 6. PARTIAL RECEIPT (Receive 30 units)
        string docRef1 = "DOC-" + Guid.NewGuid().ToString("N")[..6];
        var partialReceiveResponse = await client.PostAsJsonAsync($"/api/purchase-orders/{po.Id}/receive", new ReceivePurchaseOrderRequest
        {
            ReceiptReferenceId = docRef1,
            Items = new List<ReceivePurchaseOrderLineItem>
            {
                new ReceivePurchaseOrderLineItem { PurchaseOrderLineId = lineId, QuantityToReceive = 30m }
            }
        });
        Assert.Equal(HttpStatusCode.OK, partialReceiveResponse.StatusCode);
        var partialPo = await partialReceiveResponse.Content.ReadFromJsonAsync<PurchaseOrderResponse>();
        Assert.NotNull(partialPo);
        Assert.Equal(PurchaseOrderStatuses.PartiallyReceived, partialPo.Status);

        // DATABASE AUDIT: Verify that a StockMovement of type Purchase was created in the warehouse
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            var movements = await db.StockMovements
                .Where(sm => sm.WarehouseId == env.WarehouseId && sm.ProductId == env.ProductId)
                .ToListAsync();
            Assert.Single(movements);
            Assert.Equal(30m, movements[0].Quantity);
            Assert.Equal(StockMovementType.Purchase, movements[0].Type);
            Assert.Equal("GoodsReceipt", movements[0].ReferenceType);
        }

        // 7. DUPLICATE RECEIPT ID PREVENTION (Submitting same docRef1 again) -> MUST FAIL
        var duplicateResponse = await client.PostAsJsonAsync($"/api/purchase-orders/{po.Id}/receive", new ReceivePurchaseOrderRequest
        {
            ReceiptReferenceId = docRef1,
            Items = new List<ReceivePurchaseOrderLineItem>
            {
                new ReceivePurchaseOrderLineItem { PurchaseOrderLineId = lineId, QuantityToReceive = 10m }
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, duplicateResponse.StatusCode);

        // 8. FINAL RECEIPT (Receive remaining 20 units) -> Transitions to 'Received'
        string docRef2 = "DOC-" + Guid.NewGuid().ToString("N")[..6];
        var finalReceiveResponse = await client.PostAsJsonAsync($"/api/purchase-orders/{po.Id}/receive", new ReceivePurchaseOrderRequest
        {
            ReceiptReferenceId = docRef2,
            Items = new List<ReceivePurchaseOrderLineItem>
            {
                new ReceivePurchaseOrderLineItem { PurchaseOrderLineId = lineId, QuantityToReceive = 20m }
            }
        });
        Assert.Equal(HttpStatusCode.OK, finalReceiveResponse.StatusCode);
        var finalPo = await finalReceiveResponse.Content.ReadFromJsonAsync<PurchaseOrderResponse>();
        Assert.NotNull(finalPo);
        Assert.Equal(PurchaseOrderStatuses.Received, finalPo.Status);

        // DATABASE AUDIT: Total stock in warehouse must now be 30 + 20 = 50 units
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            decimal totalStock = await db.StockMovements
                .Where(sm => sm.WarehouseId == env.WarehouseId && sm.ProductId == env.ProductId)
                .SumAsync(sm => sm.Quantity);
            Assert.Equal(50m, totalStock);
        }
    }

    #endregion

    #region Sales Order Lifecycle Tests

    [Fact]
    public async Task SalesOrder_FullLifecycle_FromDraftToFulfilled_WithStockValidation()
    {
        // 1. ARRANGE
        var env = await SeedEnvironmentAsync();
        var client = _factory.CreateClient();

        // Seed 40 units physical stock in Warehouse
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            db.StockMovements.Add(new StockMovement
            {
                Id = Guid.NewGuid(),
                WarehouseId = env.WarehouseId,
                ProductId = env.ProductId,
                Quantity = 40m,
                Type = StockMovementType.Purchase,
                CreatedByUserId = "test-admin-id",
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        // 2. CREATE SALES ORDER (Starts in Draft)
        var createRequest = new CreateSalesOrderRequest
        {
            CustomerId = env.CustomerId,
            WarehouseId = env.WarehouseId,
            OrderDate = DateTime.UtcNow,
            Lines = new List<CreateSalesOrderLineRequest>
            {
                new CreateSalesOrderLineRequest
                {
                    ProductId = env.ProductId,
                    QuantityOrdered = 25m,
                    UnitPrice = 200m
                }
            }
        };

        var createResponse = await client.PostAsJsonAsync("/api/sales-orders", createRequest);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var so = await createResponse.Content.ReadFromJsonAsync<SalesOrderResponse>();
        Assert.NotNull(so);
        Assert.Equal(SalesOrderStatuses.Draft, so.Status);
        var lineId = so.Lines.First().Id;

        // 3. ATTEMPT FULFILLMENT WHILE DRAFT -> MUST FAIL
        var earlyFulfillResponse = await client.PostAsJsonAsync($"/api/sales-orders/{so.Id}/fulfill", new FulfillSalesOrderRequest
        {
            Items = new List<FulfillSalesOrderLineItem>
            {
                new FulfillSalesOrderLineItem { SalesOrderLineId = lineId, QuantityToFulfill = 25m }
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, earlyFulfillResponse.StatusCode);

        // 4. CONFIRM SALES ORDER -> Transitions to 'Confirmed'
        var confirmResponse = await client.PostAsync($"/api/sales-orders/{so.Id}/confirm", null);
        Assert.Equal(HttpStatusCode.OK, confirmResponse.StatusCode);
        var confirmedSo = await confirmResponse.Content.ReadFromJsonAsync<SalesOrderResponse>();
        Assert.NotNull(confirmedSo);
        Assert.Equal(SalesOrderStatuses.Confirmed, confirmedSo.Status);

        // 5. ATTEMPT FULFILLMENT EXCEEDING PHYSICAL STOCK
        // Warehouse only has 40 units. If an order asks for 50 units, it must fail.
        var bigOrderRequest = new CreateSalesOrderRequest
        {
            CustomerId = env.CustomerId,
            WarehouseId = env.WarehouseId,
            Lines = new List<CreateSalesOrderLineRequest>
            {
                new CreateSalesOrderLineRequest { ProductId = env.ProductId, QuantityOrdered = 50m, UnitPrice = 200m }
            }
        };
        var bigSoRes = await client.PostAsJsonAsync("/api/sales-orders", bigOrderRequest);
        var bigSo = await bigSoRes.Content.ReadFromJsonAsync<SalesOrderResponse>();
        await client.PostAsync($"/api/sales-orders/{bigSo!.Id}/confirm", null);

        var failFulfillResponse = await client.PostAsJsonAsync($"/api/sales-orders/{bigSo.Id}/fulfill", new FulfillSalesOrderRequest
        {
            Items = new List<FulfillSalesOrderLineItem>
            {
                new FulfillSalesOrderLineItem { SalesOrderLineId = bigSo.Lines.First().Id, QuantityToFulfill = 50m }
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, failFulfillResponse.StatusCode);

        // 6. VALID FULFILLMENT (Fulfill 25 units from available 40 units)
        var validFulfillResponse = await client.PostAsJsonAsync($"/api/sales-orders/{so.Id}/fulfill", new FulfillSalesOrderRequest
        {
            Items = new List<FulfillSalesOrderLineItem>
            {
                new FulfillSalesOrderLineItem { SalesOrderLineId = lineId, QuantityToFulfill = 25m }
            }
        });
        Assert.Equal(HttpStatusCode.OK, validFulfillResponse.StatusCode);
        var fulfilledSo = await validFulfillResponse.Content.ReadFromJsonAsync<SalesOrderResponse>();
        Assert.NotNull(fulfilledSo);
        Assert.Equal(SalesOrderStatuses.Fulfilled, fulfilledSo.Status);

        // DATABASE AUDIT: Physical stock in warehouse must now be 40 - 25 = 15 units
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            var movements = await db.StockMovements
                .Where(sm => sm.WarehouseId == env.WarehouseId && sm.ProductId == env.ProductId)
                .ToListAsync();

            decimal currentStock = movements.Sum(sm =>
                (sm.Type == StockMovementType.Purchase ? sm.Quantity :
                 sm.Type == StockMovementType.Sale ? -sm.Quantity : 0m));

            Assert.Equal(15m, currentStock);

            var saleMovement = movements.FirstOrDefault(sm => sm.Type == StockMovementType.Sale);
            Assert.NotNull(saleMovement);
            Assert.Equal(25m, saleMovement.Quantity);
            Assert.Equal("SalesOrder", saleMovement.ReferenceType);
        }
    }

    [Fact]
    public async Task UpdateDraftPurchaseOrder_WithIneligibleProduct_ReturnsBadRequest()
    {
        var client = _factory.CreateClient();
        var env = await SeedEnvironmentAsync();

        Guid forbiddenProductId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            var allowedCatId = await db.Products.Where(p => p.Id == env.ProductId).Select(p => p.CategoryId).FirstAsync();
            var wh = await db.Warehouses.FirstAsync(w => w.Id == env.WarehouseId);
            wh.CanAcceptAllCategories = false;
            db.WarehouseCategoryRestrictions.Add(new WarehouseCategoryRestriction
            {
                Id = Guid.NewGuid(),
                WarehouseId = env.WarehouseId,
                CategoryId = allowedCatId
            });

            var forbiddenCatId = Guid.NewGuid();
            db.Categories.Add(new Category { Id = forbiddenCatId, Name = "Forbidden Cat " + Guid.NewGuid().ToString("N")[..6], IsActive = true });
            var uomId = await db.UnitOfMeasures.Select(u => u.Id).FirstAsync();

            forbiddenProductId = Guid.NewGuid();
            db.Products.Add(new Product
            {
                Id = forbiddenProductId,
                Name = "Forbidden Product",
                Sku = "FORB-" + Guid.NewGuid().ToString("N")[..6],
                CategoryId = forbiddenCatId,
                UnitOfMeasureId = uomId,
                IsActive = true
            });
            await db.SaveChangesAsync();
        }

        var createRes = await client.PostAsJsonAsync("/api/purchase-orders", new CreatePurchaseOrderRequest
        {
            SupplierId = env.SupplierId,
            WarehouseId = env.WarehouseId,
            Lines = new List<CreatePurchaseOrderLineRequest>
            {
                new() { ProductId = env.ProductId, QuantityOrdered = 5m, UnitCost = 10m }
            }
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var po = await createRes.Content.ReadFromJsonAsync<PurchaseOrderResponse>();

        var updateRes = await client.PutAsJsonAsync($"/api/purchase-orders/{po!.Id}", new UpdatePurchaseOrderRequest
        {
            Lines = new List<CreatePurchaseOrderLineRequest>
            {
                new() { ProductId = forbiddenProductId, QuantityOrdered = 5m, UnitCost = 10m }
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, updateRes.StatusCode);
    }

    [Fact]
    public async Task ReceivePurchaseOrder_WithDuplicateLineIdsExceedingOrdered_ReturnsBadRequest()
    {
        var client = _factory.CreateClient();
        var env = await SeedEnvironmentAsync();

        var createRes = await client.PostAsJsonAsync("/api/purchase-orders", new CreatePurchaseOrderRequest
        {
            SupplierId = env.SupplierId,
            WarehouseId = env.WarehouseId,
            Lines = new List<CreatePurchaseOrderLineRequest>
            {
                new() { ProductId = env.ProductId, QuantityOrdered = 10m, UnitCost = 15m }
            }
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var po = await createRes.Content.ReadFromJsonAsync<PurchaseOrderResponse>();

        var submitRes = await client.PostAsync($"/api/purchase-orders/{po!.Id}/submit", null);
        Assert.Equal(HttpStatusCode.OK, submitRes.StatusCode);

        var lineId = po.Lines.First().Id;
        var receiveRes = await client.PostAsJsonAsync($"/api/purchase-orders/{po.Id}/receive", new ReceivePurchaseOrderRequest
        {
            Items = new List<ReceivePurchaseOrderLineItem>
            {
                new() { PurchaseOrderLineId = lineId, QuantityToReceive = 8m },
                new() { PurchaseOrderLineId = lineId, QuantityToReceive = 8m }
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, receiveRes.StatusCode);
    }

    [Fact]
    public async Task CreateSalesOrder_WithZeroSellingPrice_DoesNotFallbackToSupplierCost()
    {
        var client = _factory.CreateClient();
        var env = await SeedEnvironmentAsync();

        Guid zeroPriceProdId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            var catId = await db.Products.Where(p => p.Id == env.ProductId).Select(p => p.CategoryId).FirstAsync();
            var uomId = await db.UnitOfMeasures.Select(u => u.Id).FirstAsync();
            zeroPriceProdId = Guid.NewGuid();

            db.Products.Add(new Product
            {
                Id = zeroPriceProdId,
                Name = "Zero Selling Price Product",
                Sku = "ZSP-" + Guid.NewGuid().ToString("N")[..6],
                CategoryId = catId,
                UnitOfMeasureId = uomId,
                SellingPrice = 0m,
                IsActive = true
            });

            db.SupplierProducts.Add(new SupplierProduct
            {
                Id = Guid.NewGuid(),
                SupplierId = env.SupplierId,
                ProductId = zeroPriceProdId,
                LastPurchasePrice = 42.50m,
                IsPreferred = true,
                IsActive = true
            });

            await db.SaveChangesAsync();
        }

        var soRes = await client.PostAsJsonAsync("/api/sales-orders", new CreateSalesOrderRequest
        {
            CustomerId = env.CustomerId,
            WarehouseId = env.WarehouseId,
            Lines = new List<CreateSalesOrderLineRequest>
            {
                new() { ProductId = zeroPriceProdId, QuantityOrdered = 2m, UnitPrice = 0m }
            }
        });
        Assert.Equal(HttpStatusCode.Created, soRes.StatusCode);
        var so = await soRes.Content.ReadFromJsonAsync<SalesOrderResponse>();
        Assert.NotNull(so);
        Assert.Equal(0m, so.Lines.First().UnitPrice);
    }

    [Fact]
    public async Task GoodsReceiptAndCosting_PersistsReceiptsSnapshotsAndUnitCost()
    {
        var client = _factory.CreateClient();
        var env = await SeedEnvironmentAsync();

        string originalName;
        string originalSku;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            var prod = await db.Products.FirstAsync(p => p.Id == env.ProductId);
            originalName = prod.Name;
            originalSku = prod.Sku;
        }

        var createRes = await client.PostAsJsonAsync("/api/purchase-orders", new CreatePurchaseOrderRequest
        {
            SupplierId = env.SupplierId,
            WarehouseId = env.WarehouseId,
            Lines = new List<CreatePurchaseOrderLineRequest>
            {
                new() { ProductId = env.ProductId, QuantityOrdered = 10m, UnitCost = 18.50m }
            }
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var po = await createRes.Content.ReadFromJsonAsync<PurchaseOrderResponse>();
        Assert.NotNull(po);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/purchase-orders/{po.Id}/submit", null)).StatusCode);

        var lineId = po.Lines.First().Id;
        var receiveRes = await client.PostAsJsonAsync($"/api/purchase-orders/{po.Id}/receive", new ReceivePurchaseOrderRequest
        {
            ReceiptReferenceId = "INV-2026-88",
            Items = new List<ReceivePurchaseOrderLineItem>
            {
                new() { PurchaseOrderLineId = lineId, QuantityToReceive = 4m, Notes = "Box 1 inspected" }
            }
        });
        Assert.Equal(HttpStatusCode.OK, receiveRes.StatusCode);

        // Duplicate receipt reference rejected
        var dupRes = await client.PostAsJsonAsync($"/api/purchase-orders/{po.Id}/receive", new ReceivePurchaseOrderRequest
        {
            ReceiptReferenceId = "INV-2026-88",
            Items = new List<ReceivePurchaseOrderLineItem>
            {
                new() { PurchaseOrderLineId = lineId, QuantityToReceive = 2m }
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, dupRes.StatusCode);

        // Rename catalog product and verify PO & receipt preserve transaction-time snapshot
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            var prod = await db.Products.FirstAsync(p => p.Id == env.ProductId);
            prod.Name = "Renamed Product";
            prod.Sku = "RENAMED-999";
            await db.SaveChangesAsync();

            var movement = await db.StockMovements.SingleAsync(sm => sm.WarehouseId == env.WarehouseId && sm.Type == StockMovementType.Purchase);
            Assert.Equal("GoodsReceipt", movement.ReferenceType);
            Assert.Equal(18.50m, movement.UnitCost);
        }

        var poAfterRename = await client.GetFromJsonAsync<PurchaseOrderResponse>($"/api/purchase-orders/{po.Id}");
        Assert.NotNull(poAfterRename);
        Assert.Equal(originalName, poAfterRename.Lines.Single().ProductName);
        Assert.Equal(originalSku, poAfterRename.Lines.Single().ProductSku);

        var receipts = await client.GetFromJsonAsync<List<GoodsReceiptResponse>>($"/api/purchase-orders/{po.Id}/receipts");
        Assert.NotNull(receipts);
        var receipt = Assert.Single(receipts);
        Assert.Equal("INV-2026-88", receipt.ReceiptReferenceNumber);
        var receiptLine = Assert.Single(receipt.Lines);
        Assert.Equal(4m, receiptLine.QuantityReceived);
        Assert.Equal(18.50m, receiptLine.UnitCost);
        Assert.Equal("Box 1 inspected", receiptLine.Notes);
        Assert.Equal(originalName, receiptLine.ProductName);
    }

    #endregion
}
