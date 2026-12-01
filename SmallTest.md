# Small Route Smoke Test (`SmallTest.md`)

This document summarizes and includes the lightweight smoke tests covering both **Backend ASP.NET Core Web API routes** (`InventoryManagementSystem.API`) and **Frontend React Router routes** (`inventory-frontend`).

---

## 1. Test Execution Summary

| Suite | Test File | Runner Command | Result |
| :--- | :--- | :--- | :--- |
| **Backend API Routes** | `InventoryManagementSystem/RouteSmokeTests.cs` | `dotnet test InventoryManagementSystem/InventoryManagementSystem.IntegrationTests.csproj --filter "FullyQualifiedName~RouteSmokeTests"` | **34 / 34 Passed** (`0 Failed`) |
| **Frontend App Routes** | `inventory-frontend/src/routes.smoke.test.js` | `node --test inventory-frontend/src/routes.smoke.test.js` | **2 / 2 Passed** (`0 Failed`) |

---

## 2. Backend API Route Coverage Matrix

Tested through `WebApplicationFactory<Program>` (`CustomWebApplicationFactory`) against the real ASP.NET Core routing, authentication, and warehouse authorization pipeline:

| Route | Method | Unauthenticated | Unassigned User | Assigned Employee | Global Admin |
| :--- | :---: | :---: | :---: | :---: | :---: |
| `/api/auth/login` (valid / invalid) | `POST` | `200` / `401` | — | — | — |
| `/api/auth/me` | `GET` | `401` | — | — | `200` |
| `/api/products` | `GET` | `401` | — | — | `200` |
| `/api/categories` | `GET` | `401` | — | — | `200` |
| `/api/brands` | `GET` | `401` | — | — | `200` |
| `/api/unit-of-measures` | `GET` | `401` | — | — | `200` |
| `/api/adjustment-reasons` | `GET` | `401` | — | — | `200` |
| `/api/warehouses` | `GET` | `401` | — | — | `200` |
| `/api/customers` | `GET` | `401` | — | — | `200` |
| `/api/suppliers` | `GET` | `401` | — | — | `200` |
| `/api/supplier-products` | `GET` | `401` | — | — | `200` |
| `/api/purchase-orders` | `GET` | `401` | — | — | `200` |
| `/api/sales-orders` | `GET` | `401` | — | — | `200` |
| `/api/audit-logs` | `GET` | `401` | — | — | `200` |
| `/api/forecasting?horizonDays=30` | `GET` | `401` | — | — | `200` |
| `/api/forecasting/summary?horizonDays=30` | `GET` | — | — | — | `200` |
| `/api/assistant/suggested-prompts` | `GET` | `401` | — | — | `200` |
| `/api/warehouse-assignments` | `GET` | `401` | — | `403` | `200` |
| `/api/warehouses/{warehouseId}` | `GET` | — | `404` *(anti-enumeration)* | `200` | — |
| `/api/warehouses/{warehouseId}/inventory` | `GET` | — | `403` | `200` | — |
| `/api/warehouses/{warehouseId}/analytics` | `GET` | — | `403` | `200` | — |
| `/api/warehouses/{warehouseId}/activity-summary` | `GET` | — | `403` | `200` | — |
| `/api/warehouses/{warehouseId}/replenishment/settings` | `GET` | — | `403` | `200` | — |
| `/api/warehouses/{warehouseId}/replenishment/suggestions` | `GET` | — | `403` | `200` | — |
| `/api/warehouses/{warehouseId}/stock-counts` | `GET` | — | `403` | `200` | — |
| `/api/warehouses/{warehouseId}/stock-movements/products/{productId}/current-stock` | `GET` | — | `403` | `200` | — |
| `/api/warehouses/{warehouseId}/movement-history` | `GET` | — | — | `403` | `200` |

---

## 3. Frontend Route Coverage Matrix

Verified against `inventory-frontend/src/App.jsx` and `inventory-frontend/src/context/warehousePermissions.js`:

- **Declared Routes (`19` entries):** `/login` (public), `/profile`, `/`, `/warehouses`, `/warehouses/:id`, `/products`, `/stock-movements`, `/suppliers`, `/suppliers/:id`, `/customers`, `/supplier-products`, `/purchase-orders`, `/sales-orders`, `/stock-counts`, `/replenishment`, `/audit-logs`, `/assistant`, `/forecasting`, and `*` (fallback redirect to `/`).
- **Keyboard Navigation Shortcuts:** Verified every `navigationShortcuts` target maps to a declared route in `App.jsx`.
- **Role Guards (`canVisit`):** Verified access rules across signed-out (`null`), unassigned user, Warehouse Employee, Warehouse Supervisor, and Global Admin personas.

---

## 4. Backend Route Test File (`InventoryManagementSystem/RouteSmokeTests.cs`)

```csharp
using System.Net;
using System.Net.Http.Json;
using InventoryManagementSystem.Business.Authentication.DTOs;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Identity;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace InventoryManagementSystem.IntegrationTests;

public class RouteSmokeTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public RouteSmokeTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private HttpClient CreateAnonymousClient()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UnauthenticatedHeader, "true");
        return client;
    }

    private async Task<(string AdminId, string EmployeeId, string UnassignedId, Guid WarehouseId, Guid ProductId, string Email, string Password)> SeedTestDataAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        if (!await roleManager.RoleExistsAsync("Admin"))
        {
            await roleManager.CreateAsync(new IdentityRole("Admin"));
        }

        string suffix = Guid.NewGuid().ToString("N")[..6];
        string email = $"routetest_{suffix}@inventory.test";
        const string password = "RouteTestPassword123!";

        var adminUser = new ApplicationUser
        {
            UserName = $"admin.{suffix}",
            Email = email,
            FullName = "Route Test Admin",
            EmailConfirmed = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        var createResult = await userManager.CreateAsync(adminUser, password);
        Assert.True(createResult.Succeeded);
        await userManager.AddToRoleAsync(adminUser, "Admin");

        string employeeId = $"emp-route-{suffix}";
        string unassignedId = $"unassigned-route-{suffix}";

        var category = new Category { Id = Guid.NewGuid(), Name = $"Cat-{suffix}", IsActive = true };
        var uom = new UnitOfMeasure { Id = Guid.NewGuid(), Name = $"Unit-{suffix}", Code = $"U{suffix[..3]}", IsActive = true };
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Name = $"Route Product {suffix}",
            Sku = $"SKU-RT-{suffix}",
            CategoryId = category.Id,
            UnitOfMeasureId = uom.Id,
            IsActive = true
        };
        var warehouse = new Warehouse
        {
            Id = Guid.NewGuid(),
            Name = $"Route Warehouse {suffix}",
            Code = $"WH-{suffix[..4]}",
            Address = "100 Route Test St",
            IsActive = true,
            CanAcceptAllCategories = true
        };

        db.Categories.Add(category);
        db.UnitOfMeasures.Add(uom);
        db.Products.Add(product);
        db.Warehouses.Add(warehouse);
        db.WarehouseAssignments.Add(new WarehouseAssignment
        {
            Id = Guid.NewGuid(),
            UserId = employeeId,
            WarehouseId = warehouse.Id,
            Role = WarehouseAssignmentRole.Employee,
            IsActive = true
        });

        await db.SaveChangesAsync();

        return (adminUser.Id, employeeId, unassignedId, warehouse.Id, product.Id, email, password);
    }

    [Fact]
    public async Task AuthLoginRoute_AllowsValidUserAndRejectsInvalidCredentials()
    {
        var seed = await SeedTestDataAsync();
        using var anonymous = CreateAnonymousClient();

        var validResponse = await anonymous.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = seed.Email,
            Password = seed.Password
        });
        Assert.Equal(HttpStatusCode.OK, validResponse.StatusCode);

        var invalidResponse = await anonymous.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = seed.Email,
            Password = "WrongPassword999!"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, invalidResponse.StatusCode);
    }

    [Theory]
    [InlineData("/api/auth/me")]
    [InlineData("/api/products")]
    [InlineData("/api/categories")]
    [InlineData("/api/brands")]
    [InlineData("/api/unit-of-measures")]
    [InlineData("/api/adjustment-reasons")]
    [InlineData("/api/warehouses")]
    [InlineData("/api/customers")]
    [InlineData("/api/suppliers")]
    [InlineData("/api/supplier-products")]
    [InlineData("/api/purchase-orders")]
    [InlineData("/api/sales-orders")]
    [InlineData("/api/audit-logs")]
    [InlineData("/api/forecasting?horizonDays=30")]
    [InlineData("/api/assistant/suggested-prompts")]
    [InlineData("/api/warehouse-assignments")]
    public async Task ProtectedRoutes_RejectUnauthenticatedRequestsWith401(string route)
    {
        using var anonymous = CreateAnonymousClient();
        var response = await anonymous.GetAsync(route);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/products")]
    [InlineData("/api/categories")]
    [InlineData("/api/brands")]
    [InlineData("/api/unit-of-measures")]
    [InlineData("/api/adjustment-reasons")]
    [InlineData("/api/warehouses")]
    [InlineData("/api/customers")]
    [InlineData("/api/suppliers")]
    [InlineData("/api/supplier-products")]
    [InlineData("/api/purchase-orders")]
    [InlineData("/api/sales-orders")]
    [InlineData("/api/audit-logs")]
    [InlineData("/api/forecasting?horizonDays=30")]
    [InlineData("/api/forecasting/summary?horizonDays=30")]
    [InlineData("/api/assistant/suggested-prompts")]
    [InlineData("/api/warehouse-assignments")]
    public async Task CoreApiGetRoutes_Return200ForAuthenticatedAdmin(string route)
    {
        var seed = await SeedTestDataAsync();
        using var admin = _factory.CreateUserClient(seed.AdminId, "Admin");

        var response = await admin.GetAsync(route);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ProfileAndWarehouseScopedRoutes_EnforceRoleAndAssignmentBoundaries()
    {
        var seed = await SeedTestDataAsync();
        using var admin = _factory.CreateUserClient(seed.AdminId, "Admin");
        using var employee = _factory.CreateUserClient(seed.EmployeeId, "Employee");
        using var unassigned = _factory.CreateUserClient(seed.UnassignedId, "User");

        // Profile route for persisted Identity user
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/auth/me")).StatusCode);

        string whBase = $"/api/warehouses/{seed.WarehouseId}";

        // Direct warehouse lookup returns 200 for assigned employee and 404 NotFound for unassigned user (anti-enumeration)
        Assert.Equal(HttpStatusCode.OK, (await employee.GetAsync(whBase)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await unassigned.GetAsync(whBase)).StatusCode);

        string[] employeePolicyRoutes =
        [
            $"{whBase}/inventory",
            $"{whBase}/analytics",
            $"{whBase}/activity-summary",
            $"{whBase}/replenishment/settings",
            $"{whBase}/replenishment/suggestions",
            $"{whBase}/stock-counts",
            $"{whBase}/stock-movements/products/{seed.ProductId}/current-stock"
        ];

        foreach (string route in employeePolicyRoutes)
        {
            Assert.Equal(HttpStatusCode.OK, (await employee.GetAsync(route)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await unassigned.GetAsync(route)).StatusCode);
        }

        // Supervisor-only warehouse route denies Employee (403) and allows Admin (200)
        string supervisorRoute = $"{whBase}/movement-history";
        Assert.Equal(HttpStatusCode.Forbidden, (await employee.GetAsync(supervisorRoute)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(supervisorRoute)).StatusCode);

        // Admin-only assignment route denies Employee (403) and allows Admin (200)
        Assert.Equal(HttpStatusCode.Forbidden, (await employee.GetAsync("/api/warehouse-assignments")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/warehouse-assignments")).StatusCode);
    }
}
```

---

## 5. Frontend Route Test File (`inventory-frontend/src/routes.smoke.test.js`)

```javascript
import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { createWarehousePermissions, navigationShortcuts } from './context/warehousePermissions.js';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const appSource = fs.readFileSync(path.join(__dirname, 'App.jsx'), 'utf8');

const declaredPaths = [...appSource.matchAll(/path="([^"]+)"/g)].map(match => match[1]);

test('App.jsx declares all expected public, protected, and fallback frontend routes', () => {
    const expectedRoutes = [
        '/login',
        '/profile',
        '/',
        '/warehouses',
        '/warehouses/:id',
        '/products',
        '/stock-movements',
        '/suppliers',
        '/suppliers/:id',
        '/customers',
        '/supplier-products',
        '/purchase-orders',
        '/sales-orders',
        '/stock-counts',
        '/replenishment',
        '/audit-logs',
        '/assistant',
        '/forecasting',
        '*'
    ];

    assert.deepEqual(declaredPaths, expectedRoutes);

    // Every shortcut target must correspond to a declared frontend route
    for (const target of Object.values(navigationShortcuts)) {
        assert.equal(declaredPaths.includes(target), true, `Missing route for shortcut target: ${target}`);
    }
});

test('frontend route permissions enforce role and warehouse boundaries across routes', () => {
    const admin = createWarehousePermissions({ hasGlobalAccess: true, warehouseAssignments: [] });
    const supervisor = createWarehousePermissions({
        hasGlobalAccess: false,
        warehouseAssignments: [{ warehouseId: 'wh-amman', role: 'Supervisor', isActive: true, isWarehouseActive: true }]
    });
    const employee = createWarehousePermissions({
        hasGlobalAccess: false,
        warehouseAssignments: [{ warehouseId: 'wh-amman', role: 'Employee', isActive: true, isWarehouseActive: true }]
    });
    const unassigned = createWarehousePermissions({ hasGlobalAccess: false, warehouseAssignments: [] });
    const signedOut = createWarehousePermissions(null);

    // Signed-out users cannot visit protected routes
    assert.equal(signedOut.canVisit('/'), false);
    assert.equal(signedOut.canVisit('/products'), false);

    // Unassigned authenticated users can visit non-warehouse pages, but not warehouse-scoped pages
    assert.equal(unassigned.canVisit('/'), true);
    assert.equal(unassigned.canVisit('/products'), true);
    assert.equal(unassigned.canVisit('/profile'), true);
    assert.equal(unassigned.canVisit('/warehouses'), false);
    assert.equal(unassigned.canVisit('/purchase-orders'), false);
    assert.equal(unassigned.canVisit('/forecasting'), false);

    // Employee can visit Employee-tier warehouse routes and assigned warehouse detail, but not Supervisor routes
    assert.equal(employee.canVisit('/warehouses'), true);
    assert.equal(employee.canVisit('/warehouses/wh-amman'), true);
    assert.equal(employee.canVisit('/warehouses/wh-other'), false);
    assert.equal(employee.canVisit('/stock-counts'), true);
    assert.equal(employee.canVisit('/replenishment'), true);
    assert.equal(employee.canVisit('/purchase-orders'), true);
    assert.equal(employee.canVisit('/sales-orders'), true);
    assert.equal(employee.canVisit('/forecasting'), true);
    assert.equal(employee.canVisit('/stock-movements'), false);
    assert.equal(employee.canVisit('/audit-logs'), false);

    // Supervisor can visit Supervisor-tier routes on assigned warehouse
    assert.equal(supervisor.canVisit('/stock-movements'), true);
    assert.equal(supervisor.canVisit('/audit-logs'), true);
    assert.equal(supervisor.canVisit('/warehouses/wh-amman'), true);
    assert.equal(supervisor.canVisit('/warehouses/wh-other'), false);

    // Global Admin can visit every route including any warehouse detail route
    for (const route of ['/', '/profile', '/warehouses', '/warehouses/any-id', '/stock-movements', '/audit-logs', '/forecasting']) {
        assert.equal(admin.canVisit(route), true, `Admin should be able to visit ${route}`);
    }
});
```

---

## 6. Observed Test Output

### Backend (`dotnet test`)

```text
Passed!  - Failed:     0, Passed:    34, Skipped:     0, Total:    34, Duration: 15 s - InventoryManagementSystem.IntegrationTests.dll (net8.0)
```

### Frontend (`node --test`)

```text
✔ App.jsx declares all expected public, protected, and fallback frontend routes (5.5053ms)
✔ frontend route permissions enforce role and warehouse boundaries across routes (1.4896ms)
ℹ tests 2
ℹ pass 2
ℹ fail 0
```
