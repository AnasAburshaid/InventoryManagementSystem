using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using InventoryManagementSystem.Business.Common;
using InventoryManagementSystem.Business.DTOs.WarehouseAssignment;
using InventoryManagementSystem.Business.Products.DTOs;
using InventoryManagementSystem.Business.Users.DTOs;
using InventoryManagementSystem.Business.Warehouses.DTOs;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace InventoryManagementSystem.IntegrationTests;

public class AdminManagementIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly CustomWebApplicationFactory _factory;

    public AdminManagementIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private HttpClient CreateAdminClient()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-UserId", "admin-test-user");
        client.DefaultRequestHeaders.Add("X-Test-Role", "Admin");
        return client;
    }

    private HttpClient CreateEmployeeClient()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-UserId", "member-test-user");
        client.DefaultRequestHeaders.Add("X-Test-Role", "Employee");
        return client;
    }

    [Fact]
    public async Task DeleteProduct_WhenUnreferenced_Succeeds_AndWhenReferenced_Returns409WithIntegrityBlockers()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();

        var cat = new Category { Id = Guid.NewGuid(), Name = "DelCat " + Guid.NewGuid().ToString("N")[..6], IsActive = true };
        var uom = new UnitOfMeasure { Id = Guid.NewGuid(), Name = "Each", Code = "ea" + Guid.NewGuid().ToString("N")[..4], IsActive = true };
        var wh = new Warehouse { Id = Guid.NewGuid(), Name = "DelCheck WH", Code = "DCW-" + Guid.NewGuid().ToString("N")[..4], IsActive = true, CanAcceptAllCategories = true };
        var unreferencedProduct = new Product
        {
            Id = Guid.NewGuid(),
            Name = "Unreferenced Product",
            Sku = "UNREF-" + Guid.NewGuid().ToString("N")[..6],
            CategoryId = cat.Id,
            UnitOfMeasureId = uom.Id,
            ReorderThreshold = 5,
            SellingPrice = 10m,
            IsActive = true
        };
        var referencedProduct = new Product
        {
            Id = Guid.NewGuid(),
            Name = "Referenced Product",
            Sku = "REF-" + Guid.NewGuid().ToString("N")[..6],
            CategoryId = cat.Id,
            UnitOfMeasureId = uom.Id,
            ReorderThreshold = 5,
            SellingPrice = 15m,
            IsActive = true
        };

        db.Categories.Add(cat);
        db.UnitOfMeasures.Add(uom);
        db.Warehouses.Add(wh);
        db.Products.AddRange(unreferencedProduct, referencedProduct);
        db.StockMovements.Add(new StockMovement
        {
            Id = Guid.NewGuid(),
            WarehouseId = wh.Id,
            ProductId = referencedProduct.Id,
            Type = StockMovementType.Purchase,
            Quantity = 10m,
            CreatedByUserId = "admin-test-user",
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var admin = CreateAdminClient();

        // 1. Unreferenced product deletes cleanly
        var delOk = await admin.DeleteAsync($"/api/products/{unreferencedProduct.Id}");
        Assert.Equal(HttpStatusCode.OK, delOk.StatusCode);

        // 2. Referenced product returns 409 Conflict with explicit blockers & actionRequired
        var delBlocked = await admin.DeleteAsync($"/api/products/{referencedProduct.Id}");
        Assert.Equal(HttpStatusCode.Conflict, delBlocked.StatusCode);
        var report = await delBlocked.Content.ReadFromJsonAsync<DeleteIntegrityReport>(JsonOptions);
        Assert.NotNull(report);
        Assert.False(report!.CanDelete);
        Assert.True(report.CanDeactivateInstead);
        Assert.Contains(report.Blockers, b => b.Entity == "StockMovements" && b.Count == 1 && b.IsImmutableHistory && !string.IsNullOrWhiteSpace(b.ActionRequired));
    }

    [Fact]
    public async Task DeleteWarehouse_WhenUnreferenced_Succeeds_AndWhenReferenced_Returns409WithIntegrityBlockers()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();

        var unrefWh = new Warehouse { Id = Guid.NewGuid(), Name = "Empty WH", Code = "EMP-" + Guid.NewGuid().ToString("N")[..4], IsActive = true, CanAcceptAllCategories = true };
        var refWh = new Warehouse { Id = Guid.NewGuid(), Name = "Assigned WH", Code = "ASG-" + Guid.NewGuid().ToString("N")[..4], IsActive = true, CanAcceptAllCategories = true };
        db.Warehouses.AddRange(unrefWh, refWh);
        db.WarehouseAssignments.Add(new WarehouseAssignment
        {
            Id = Guid.NewGuid(),
            WarehouseId = refWh.Id,
            UserId = "some-user-id",
            Role = WarehouseAssignmentRole.Employee,
            IsActive = true,
            AssignedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var admin = CreateAdminClient();

        // 1. Unreferenced warehouse deletes cleanly
        var delOk = await admin.DeleteAsync($"/api/warehouses/{unrefWh.Id}");
        Assert.Equal(HttpStatusCode.OK, delOk.StatusCode);

        // 2. Referenced warehouse returns 409 Conflict with WarehouseAssignments blocker
        var delBlocked = await admin.DeleteAsync($"/api/warehouses/{refWh.Id}");
        Assert.Equal(HttpStatusCode.Conflict, delBlocked.StatusCode);
        var report = await delBlocked.Content.ReadFromJsonAsync<DeleteIntegrityReport>(JsonOptions);
        Assert.NotNull(report);
        Assert.False(report!.CanDelete);
        Assert.Contains(report.Blockers, b => b.Entity == "WarehouseAssignments" && b.Count == 1 && !string.IsNullOrWhiteSpace(b.ActionRequired));
    }

    [Fact]
    public async Task UsersEndpoint_NonAdmin_Returns403Forbidden()
    {
        var employee = CreateEmployeeClient();
        var res = await employee.GetAsync("/api/users");
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task UsersEndpoint_AdminCreatesMember_UpdatesWarehouseRoleToSupervisor_AndRemovesPermission()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        var wh = new Warehouse { Id = Guid.NewGuid(), Name = "Team WH", Code = "TMW-" + Guid.NewGuid().ToString("N")[..4], IsActive = true, CanAcceptAllCategories = true };
        db.Warehouses.Add(wh);
        await db.SaveChangesAsync();

        var admin = CreateAdminClient();
        string email = $"member.{Guid.NewGuid():N}@company.com";

        var createRes = await admin.PostAsJsonAsync("/api/users", new CreateUserRequest
        {
            FullName = "New Team Member",
            Email = email,
            Password = "Password123!",
            GlobalRole = "Member",
            InitialAssignments = new List<InitialWarehouseAssignmentDto>
            {
                new() { WarehouseId = wh.Id, Role = WarehouseAssignmentRole.Employee }
            }
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);

        var created = await createRes.Content.ReadFromJsonAsync<UserSummaryResponse>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal("Employee", created!.GlobalRole);
        Assert.Single(created.WarehouseAssignments);
        var assignment = created.WarehouseAssignments.First();
        Assert.Equal(WarehouseAssignmentRole.Employee, assignment.Role);

        // Promote member to Supervisor on that warehouse
        var roleRes = await admin.PatchAsJsonAsync($"/api/warehouse-assignments/{assignment.AssignmentId}/role", new { role = "Supervisor" });
        Assert.Equal(HttpStatusCode.OK, roleRes.StatusCode);
        var updatedAssignment = await roleRes.Content.ReadFromJsonAsync<WarehouseAssignmentResponse>(JsonOptions);
        Assert.Equal(WarehouseAssignmentRole.Supervisor, updatedAssignment!.Role);

        // Remove warehouse permission
        var revokeRes = await admin.PatchAsJsonAsync($"/api/warehouse-assignments/{assignment.AssignmentId}/status", new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, revokeRes.StatusCode);
        var revokedAssignment = await revokeRes.Content.ReadFromJsonAsync<WarehouseAssignmentResponse>(JsonOptions);
        Assert.False(revokedAssignment!.IsActive);
    }
}
