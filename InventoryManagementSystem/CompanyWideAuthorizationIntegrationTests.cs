using System.Net;
using System.Net.Http.Json;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Identity;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace InventoryManagementSystem.IntegrationTests;

public class CompanyWideAuthorizationIntegrationTests(CustomWebApplicationFactory factory)
    : IClassFixture<CustomWebApplicationFactory>
{
    private static readonly Guid SupplierId = Guid.NewGuid();
    private static readonly Guid ProductId = Guid.NewGuid();

    [Theory]
    [InlineData("PUT", "capabilities/categories", HttpStatusCode.BadRequest)]
    [InlineData("PUT", "capabilities/brands", HttpStatusCode.BadRequest)]
    [InlineData("PUT", "capabilities/flags", HttpStatusCode.BadRequest)]
    [InlineData("POST", "stock/replenish", HttpStatusCode.BadRequest)]
    [InlineData("POST", "stock/replenishments", HttpStatusCode.BadRequest)]
    [InlineData("POST", "stock/adjust", HttpStatusCode.BadRequest)]
    [InlineData("POST", "stock/adjustments", HttpStatusCode.BadRequest)]
    [InlineData("GET", "stock", HttpStatusCode.OK)]
    [InlineData("GET", "stock/{productId}", HttpStatusCode.NotFound)]
    [InlineData("GET", "stock/products/{productId}", HttpStatusCode.NotFound)]
    [InlineData("GET", "stock/history", HttpStatusCode.OK)]
    [InlineData("GET", "stock/movements", HttpStatusCode.OK)]
    [InlineData("GET", "stock/products/{productId}/movements", HttpStatusCode.OK)]
    [InlineData("GET", "analytics", HttpStatusCode.NotFound)]
    public async Task SupplierOperations_RequireCompanyAdmin(
        string method, string route, HttpStatusCode expectedAdminResult)
    {
        string path = $"/api/suppliers/{SupplierId}/{route.Replace("{productId}", ProductId.ToString())}";
        object? body = method == "POST"
            ? new { ProductId, quantity = 1, notes = "Supplier count", isIncrease = true }
            : method == "PUT" ? new { } : null;

        using var employee = factory.CreateUserClient("user-emp-wh-a", "Employee");
        using var manager = factory.CreateUserClient("user-mgr-wh-a", "WarehouseManager");
        using var admin = factory.CreateUserClient("user-global-admin", "Admin");

        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(employee, method, path, body));
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(manager, method, path, body));
        Assert.Equal(expectedAdminResult, await SendAsync(admin, method, path, body));
    }

    [Fact]
    public async Task SupplierCapabilityCatalog_RemainsAvailableToWarehouseEmployees()
    {
        using var employee = factory.CreateUserClient("user-emp-wh-a", "Employee");
        Assert.Equal(HttpStatusCode.OK, await SendAsync(
            employee, "GET", $"/api/suppliers/{SupplierId}/capabilities/eligible-products"));
    }

    [Theory]
    [InlineData("GET", "", HttpStatusCode.OK)]
    [InlineData("GET", "/{id}", HttpStatusCode.NotFound)]
    [InlineData("GET", "/user/other-user", HttpStatusCode.OK)]
    [InlineData("GET", "/warehouse/{id}", HttpStatusCode.OK)]
    [InlineData("POST", "", HttpStatusCode.NotFound)]
    [InlineData("PATCH", "/{id}/status", HttpStatusCode.NotFound)]
    [InlineData("PATCH", "/{id}/role", HttpStatusCode.NotFound)]
    public async Task WarehouseAssignmentOperations_RequireCompanyAdmin(
        string method, string route, HttpStatusCode expectedAdminResult)
    {
        string path = $"/api/warehouse-assignments{route.Replace("{id}", Guid.NewGuid().ToString())}";
        object? body = method != "GET"
            ? new { userId = "other-user", warehouseId = Guid.NewGuid(), role = "Employee", isActive = false }
            : null;

        using var manager = factory.CreateUserClient("user-mgr-wh-a", "WarehouseManager");
        using var admin = factory.CreateUserClient("user-global-admin", "Admin");

        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(manager, method, path, body));
        Assert.Equal(expectedAdminResult, await SendAsync(admin, method, path, body));
    }

    [Fact]
    public async Task ChangeAssignmentRole_PersistsValidRoleAndRejectsMissingOrUndefinedRoles()
    {
        Guid id = await CreateInactiveAssignmentAsync(warehouseActive: true);
        string path = $"/api/warehouse-assignments/{id}";
        using var admin = factory.CreateUserClient("user-global-admin", "Admin");

        Assert.Equal(HttpStatusCode.OK, await SendAsync(admin, "PATCH", $"{path}/role", new { role = "Supervisor" }));
        Assert.Equal(HttpStatusCode.BadRequest, await SendAsync(admin, "PATCH", $"{path}/role", new { role = 999 }));
        Assert.Equal(HttpStatusCode.BadRequest, await SendAsync(admin, "PATCH", $"{path}/role", new { }));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        var assignment = await db.WarehouseAssignments.FindAsync(id);
        Assert.NotNull(assignment);
        Assert.Equal(WarehouseAssignmentRole.Supervisor, assignment.Role);
        Assert.False(assignment.IsActive);
    }

    [Fact]
    public async Task CreateWarehouseAssignment_RejectsUndefinedRole()
    {
        using var admin = factory.CreateUserClient("user-global-admin", "Admin");
        var body = new { userId = "other-user", warehouseId = Guid.NewGuid(), role = 999 };
        Assert.Equal(HttpStatusCode.BadRequest, await SendAsync(admin, "POST", "/api/warehouse-assignments", body));
    }

    [Theory]
    [InlineData(false, true, HttpStatusCode.NotFound)]
    [InlineData(true, false, HttpStatusCode.NotFound)]
    [InlineData(true, true, HttpStatusCode.OK)]
    public async Task ReactivateAssignment_RequiresActiveWarehouseAndUser(
        bool warehouseActive, bool hasActiveUser, HttpStatusCode expectedStatus)
    {
        Guid id = await CreateInactiveAssignmentAsync(warehouseActive, hasActiveUser);
        using var admin = factory.CreateUserClient("user-global-admin", "Admin");

        Assert.Equal(expectedStatus, await SendAsync(
            admin, "PATCH", $"/api/warehouse-assignments/{id}/status", new { isActive = true }));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        var assignment = await db.WarehouseAssignments.FindAsync(id);
        Assert.NotNull(assignment);
        Assert.Equal(expectedStatus == HttpStatusCode.OK, assignment.IsActive);
    }

    [Fact]
    public async Task ReactivateAssignment_RejectsAnUndefinedStoredRole()
    {
        Guid id = await CreateInactiveAssignmentAsync(warehouseActive: true, role: (WarehouseAssignmentRole)999);
        using var admin = factory.CreateUserClient("user-global-admin", "Admin");

        Assert.Equal(HttpStatusCode.BadRequest, await SendAsync(
            admin, "PATCH", $"/api/warehouse-assignments/{id}/status", new { isActive = true }));
    }

    private async Task<Guid> CreateInactiveAssignmentAsync(
        bool warehouseActive, bool hasActiveUser = true, WarehouseAssignmentRole role = WarehouseAssignmentRole.Employee)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        var warehouse = new Warehouse
        {
            Id = Guid.NewGuid(),
            Name = "Assignment test warehouse",
            Code = Guid.NewGuid().ToString("N")[..10],
            Address = "Assignment test warehouse",
            IsActive = warehouseActive
        };
        string userId = "missing-identity";
        if (hasActiveUser)
        {
            var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var existingUser = await userManager.FindByEmailAsync(configuration["InitialAdmin:Email"]!);
            Assert.NotNull(existingUser);
            userId = existingUser.Id;
        }

        var assignment = new WarehouseAssignment
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            WarehouseId = warehouse.Id,
            Role = role,
            IsActive = false
        };
        db.AddRange(warehouse, assignment);
        await db.SaveChangesAsync();
        return assignment.Id;
    }

    private static async Task<HttpStatusCode> SendAsync(
        HttpClient client, string method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (body is not null)
            request.Content = JsonContent.Create(body);

        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }
}
