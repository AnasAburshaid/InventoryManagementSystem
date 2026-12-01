using Microsoft.AspNetCore.Identity;
using System.Data;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagementSystem.DataAccess.Identity.Seeding;

public class IdentitySeeder
{
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationIdentityDbContext _identity;

    public IdentitySeeder(
        RoleManager<IdentityRole> roleManager,
        UserManager<ApplicationUser> userManager,
        ApplicationIdentityDbContext identity)
    {
        _roleManager = roleManager;
        _userManager = userManager;
        _identity = identity;
    }

    public async Task SeedAsync(string adminEmail,string adminPassword,string adminFullName)
    {
        await SeedRolesAsync();

        await SeedAdminAsync(
            adminEmail,
            adminPassword,
            adminFullName);
    }

    private async Task SeedRolesAsync()
    {
        string[] roleNames =
        {
            "Admin",
            "WarehouseManager",
            "Employee"
        };

        foreach (string roleName in roleNames)
        {
            bool roleExists =
                await _roleManager.RoleExistsAsync(roleName);

            if (roleExists)
            {
                continue;
            }

            IdentityResult result =
                await _roleManager.CreateAsync(
                    new IdentityRole(roleName));

            if (!result.Succeeded)
            {
                string errors = string.Join(
                    ", ",
                    result.Errors.Select(error => error.Description));

                throw new InvalidOperationException(
                    $"Failed to create role '{roleName}': {errors}");
            }
        }
    }

    private async Task SeedAdminAsync(
        string adminEmail,
        string adminPassword,
        string adminFullName)
    {
        if ((await _userManager.GetUsersInRoleAsync("Admin")).Count != 0)
            return;

        // Bootstrap the account and its role together. Later starts identify it by role.
        await using var transaction = _identity.Database.IsSqlServer()
            ? await _identity.Database.BeginTransactionAsync(IsolationLevel.Serializable)
            : null;
        if ((await _userManager.GetUsersInRoleAsync("Admin")).Count != 0)
            return;

        if (await _userManager.FindByEmailAsync(adminEmail) is not null)
            throw new InvalidOperationException("The initial Admin email belongs to an existing non-admin account.");

        var adminUser = new ApplicationUser
        {
            UserName = adminEmail,
            Email = adminEmail,
            FullName = adminFullName,
            EmailConfirmed = true,
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };

        var createResult = await _userManager.CreateAsync(adminUser, adminPassword);
        if (!createResult.Succeeded)
        {
            var errors = string.Join(", ", createResult.Errors.Select(error => error.Code));
            throw new InvalidOperationException($"Failed to create the initial Admin user ({errors}).");
        }

        IdentityResult roleResult =
            await _userManager.AddToRoleAsync(
                adminUser,
                "Admin");

        if (!roleResult.Succeeded)
        {
            string errors = string.Join(
                ", ",
                roleResult.Errors.Select(error => error.Description));

            throw new InvalidOperationException(
                $"Failed to assign the Admin role: {errors}");
        }

        if (transaction is not null)
            await transaction.CommitAsync();
    }
}
