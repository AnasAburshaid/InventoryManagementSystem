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
