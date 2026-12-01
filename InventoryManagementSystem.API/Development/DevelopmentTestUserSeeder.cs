using InventoryManagementSystem.Business.DTOs.WarehouseAssignment;
using InventoryManagementSystem.Business.WarehouseAssignments;
using InventoryManagementSystem.Business.WarehouseAssignments.DTOs;
using InventoryManagementSystem.Business.WarehouseAssignments.Services;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Identity;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagementSystem.API.Development;

internal sealed class DevelopmentUserSeedException(string message) : InvalidOperationException(message);

public sealed class DevelopmentTestUserSeeder(
    IHostEnvironment environment,
    UserManager<ApplicationUser> users,
    InventoryDbContext inventory,
    IWarehouseAssignmentService assignments)
{
    private static readonly (string Code, string Name)[] Locations =
    [
        ("WH-CENTRAL", "Amman Central DC"),
        ("WH-COLD", "Zarqa Cold Storage"),
        ("WH-TECH", "Irbid Tech Hub")
    ];

    private static readonly Account[] Accounts =
    [
        new("manager.amman", "Development Amman Manager", [new("WH-CENTRAL", WarehouseAssignmentRole.Manager)]),
        new("supervisor.amman", "Development Amman Supervisor", [new("WH-CENTRAL", WarehouseAssignmentRole.Supervisor)]),
        new("employee.amman", "Development Amman Employee", [new("WH-CENTRAL", WarehouseAssignmentRole.Employee)]),
        new("employee.zarqa", "Development Zarqa Employee", [new("WH-COLD", WarehouseAssignmentRole.Employee)]),
        new("regional.manager", "Development Regional Manager",
            [new("WH-COLD", WarehouseAssignmentRole.Manager), new("WH-TECH", WarehouseAssignmentRole.Supervisor)]),
        new("unassigned.user", "Development Unassigned User", []),
        new("revoked.user", "Development Revoked User",
            [new("WH-CENTRAL", WarehouseAssignmentRole.Supervisor, false), new("WH-COLD", WarehouseAssignmentRole.Employee)])
    ];

    public async Task<int> ProvisionAsync(string password, CancellationToken cancellationToken = default)
    {
        if (!environment.IsDevelopment())
            throw new DevelopmentUserSeedException("Test user provisioning requires Development.");

        if (string.IsNullOrWhiteSpace(password) || password.Length < 16)
            throw new DevelopmentUserSeedException(
                "Set DevelopmentTestUsers__Password to a development-only password of at least 16 characters.");

        var admins = await users.GetUsersInRoleAsync("Admin");
        if (admins.Count != 1 || !admins[0].IsActive)
            throw new DevelopmentUserSeedException("Expected exactly one existing, active global Admin.");

        var warehouseIds = new Dictionary<string, Guid>();
        foreach (var (code, name) in Locations)
        {
            var warehouse = await inventory.Warehouses.AsNoTracking()
                .SingleOrDefaultAsync(row => row.Code == code, cancellationToken);
            if (warehouse is null || !warehouse.IsActive || warehouse.Name != name)
                throw new DevelopmentUserSeedException($"Expected the active warehouse {name} ({code}).");

            warehouseIds.Add(code, warehouse.Id);
        }

        var missingAccounts = new List<Account>();
        foreach (var account in Accounts)
        {
            var byName = await users.FindByNameAsync(account.Alias);
            var byEmail = await users.FindByEmailAsync(account.Email);
            if (byName is null && byEmail is null)
            {
                missingAccounts.Add(account);
                continue;
            }

            if (byName is null || byEmail?.Id != byName.Id ||
                !byName.IsActive || !byName.EmailConfirmed || !await users.HasPasswordAsync(byName) ||
                (await users.GetRolesAsync(byName)).Count != 0)
                throw new DevelopmentUserSeedException($"An existing account conflicts with {account.Alias}.");

            var current = await assignments.GetByUserIdAsync(byName.Id);
            var expected = account.Assignments.Select(row => (WarehouseId: warehouseIds[row.Code], row.Role, row.IsActive));
            if (current.Count != account.Assignments.Length ||
                !expected.ToHashSet().SetEquals(current.Select(row => (row.WarehouseId, row.Role, row.IsActive))))
                throw new DevelopmentUserSeedException($"Existing warehouse assignments differ for {account.Alias}.");
        }

        foreach (var account in missingAccounts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var user = new ApplicationUser
            {
                UserName = account.Alias,
                Email = account.Email,
                EmailConfirmed = true,
                FullName = account.FullName,
                IsActive = true
            };

            var result = await users.CreateAsync(user, password);
            if (!result.Succeeded)
                throw new DevelopmentUserSeedException(
                    $"Identity rejected {account.Alias} ({string.Join(", ", result.Errors.Select(error => error.Code))}).");

            if (!await users.CheckPasswordAsync(user, password))
                throw new DevelopmentUserSeedException($"Identity could not verify the password for {account.Alias}.");

            foreach (var assignment in account.Assignments)
            {
                var created = await assignments.CreateAsync(new CreateWarehouseAssignmentRequest
                {
                    UserId = user.Id,
                    WarehouseId = warehouseIds[assignment.Code],
                    Role = assignment.Role
                });
                if (created.Status != WarehouseAssignmentOperationStatus.Success || created.Data is null)
                    throw new DevelopmentUserSeedException(
                        $"Could not assign {account.Alias} to {assignment.Code} ({created.Status}).");

                if (!assignment.IsActive)
                {
                    var revoked = await assignments.ChangeStatusAsync(created.Data.Id,
                        new ChangeWarehouseAssignmentStatusRequest { IsActive = false });
                    if (revoked.Status != WarehouseAssignmentOperationStatus.Success)
                        throw new DevelopmentUserSeedException(
                            $"Could not revoke the {assignment.Code} assignment for {account.Alias} ({revoked.Status}).");
                }
            }
        }

        return missingAccounts.Count;
    }

    private sealed record Assignment(string Code, WarehouseAssignmentRole Role, bool IsActive = true);

    private sealed record Account(string Alias, string FullName, Assignment[] Assignments)
    {
        public string Email => $"{Alias}@inventory.example.test";
    }
}
