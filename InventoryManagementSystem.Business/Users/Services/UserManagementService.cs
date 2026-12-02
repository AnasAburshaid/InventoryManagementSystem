using InventoryManagementSystem.Business.AuditLogs.Services;
using InventoryManagementSystem.Business.Authentication;
using InventoryManagementSystem.Business.Users.DTOs;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Identity;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace InventoryManagementSystem.Business.Users.Services;

public enum UserManagementStatus
{
    Success,
    NotFound,
    DuplicateEmail,
    InvalidRole,
    PasswordValidationFailed,
    CannotModifySelf,
    InvalidWarehouse
}

public sealed class UserManagementResult<T>
{
    public UserManagementStatus Status { get; init; }
    public T? Data { get; init; }
    public string? ErrorMessage { get; init; }
}

public class UserManagementService
{
    private static readonly HashSet<string> AllowedGlobalRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "Admin",
        "Employee",
        "WarehouseManager"
    };

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly ApplicationIdentityDbContext _identityDb;
    private readonly InventoryDbContext _inventoryDb;
    private readonly IAuditLogService? _auditLogService;
    private readonly IConfiguration? _configuration;

    public UserManagementService(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        ApplicationIdentityDbContext identityDb,
        InventoryDbContext inventoryDb,
        IAuditLogService? auditLogService = null,
        IConfiguration? configuration = null)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _identityDb = identityDb;
        _inventoryDb = inventoryDb;
        _auditLogService = auditLogService;
        _configuration = configuration;
    }

    public async Task<IReadOnlyCollection<UserSummaryResponse>> GetAllAsync(CancellationToken ct = default)
    {
        var users = await _identityDb.Users
            .AsNoTracking()
            .OrderByDescending(u => u.CreatedAt)
            .Select(u => new
            {
                u.Id,
                FullName = u.FullName ?? string.Empty,
                Email = u.Email ?? string.Empty,
                u.IsActive,
                u.CreatedAt
            })
            .ToListAsync(ct);

        var userRoles = await (
            from ur in _identityDb.UserRoles.AsNoTracking()
            join r in _identityDb.Roles.AsNoTracking() on ur.RoleId equals r.Id
            select new { ur.UserId, RoleName = r.Name ?? "Employee" }
        ).ToListAsync(ct);

        var rolesByUser = userRoles
            .GroupBy(x => x.UserId)
            .ToDictionary(
                g => g.Key,
                g => g.Any(x => string.Equals(x.RoleName, "Admin", StringComparison.OrdinalIgnoreCase))
                    ? "Admin"
                    : g.First().RoleName);

        var assignments = await _inventoryDb.WarehouseAssignments
            .AsNoTracking()
            .Select(a => new
            {
                a.UserId,
                Dto = new UserWarehousePermissionDto
                {
                    AssignmentId = a.Id,
                    WarehouseId = a.WarehouseId,
                    WarehouseName = a.Warehouse != null ? a.Warehouse.Name : string.Empty,
                    WarehouseCode = a.Warehouse != null ? a.Warehouse.Code : string.Empty,
                    Role = a.Role,
                    IsActive = a.IsActive,
                    AssignedAt = a.AssignedAt
                }
            })
            .ToListAsync(ct);

        var assignmentsByUser = assignments
            .GroupBy(x => x.UserId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyCollection<UserWarehousePermissionDto>)g.Select(x => x.Dto).OrderBy(d => d.WarehouseName).ToList());

        return users.Select(u => new UserSummaryResponse
        {
            Id = u.Id,
            FullName = u.FullName,
            Email = u.Email,
            IsActive = u.IsActive,
            CreatedAt = u.CreatedAt,
            GlobalRole = rolesByUser.GetValueOrDefault(u.Id, "Employee"),
            WarehouseAssignments = assignmentsByUser.GetValueOrDefault(u.Id, Array.Empty<UserWarehousePermissionDto>())
        }).ToList();
    }

    public async Task<UserManagementResult<UserSummaryResponse>> CreateAsync(
        CreateUserRequest request,
        string actorUserId,
        CancellationToken ct = default)
    {
        string normalizedRole = NormalizeRole(request.GlobalRole);
        if (!AllowedGlobalRoles.Contains(normalizedRole))
        {
            return new UserManagementResult<UserSummaryResponse>
            {
                Status = UserManagementStatus.InvalidRole,
                ErrorMessage = "Global role must be 'Employee' (Member) or 'Admin'."
            };
        }

        string email = request.Email.Trim();
        var existing = await _userManager.FindByEmailAsync(email);
        if (existing is not null)
        {
            return new UserManagementResult<UserSummaryResponse>
            {
                Status = UserManagementStatus.DuplicateEmail,
                ErrorMessage = $"A user with email '{email}' already exists."
            };
        }

        if (request.InitialAssignments is { Count: > 0 })
        {
            var requestedWhIds = request.InitialAssignments.Select(a => a.WarehouseId).Distinct().ToList();
            int validWhCount = await _inventoryDb.Warehouses
                .AsNoTracking()
                .CountAsync(w => requestedWhIds.Contains(w.Id) && w.IsActive, ct);
            if (validWhCount != requestedWhIds.Count)
            {
                return new UserManagementResult<UserSummaryResponse>
                {
                    Status = UserManagementStatus.InvalidWarehouse,
                    ErrorMessage = "One or more selected warehouses do not exist or are inactive."
                };
            }
        }

        if (!await _roleManager.RoleExistsAsync(normalizedRole))
        {
            await _roleManager.CreateAsync(new IdentityRole(normalizedRole));
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = request.FullName.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var createResult = await _userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            return new UserManagementResult<UserSummaryResponse>
            {
                Status = UserManagementStatus.PasswordValidationFailed,
                ErrorMessage = string.Join(" ", createResult.Errors.Select(e => e.Description))
            };
        }

        await _userManager.AddToRoleAsync(user, normalizedRole);

        if (request.InitialAssignments is { Count: > 0 })
        {
            var distinctAssignments = request.InitialAssignments
                .GroupBy(a => a.WarehouseId)
                .Select(g => g.First());

            foreach (var item in distinctAssignments)
            {
                _inventoryDb.WarehouseAssignments.Add(new WarehouseAssignment
                {
                    Id = Guid.NewGuid(),
                    UserId = user.Id,
                    WarehouseId = item.WarehouseId,
                    Role = Enum.IsDefined(item.Role) ? item.Role : WarehouseAssignmentRole.Employee,
                    IsActive = true,
                    AssignedAt = DateTime.UtcNow
                });
            }

            await _inventoryDb.SaveChangesAsync(ct);
        }

        if (_auditLogService is not null)
        {
            await _auditLogService.LogAsync(
                "CreateUser",
                "ApplicationUser",
                user.Id,
                null,
                new
                {
                    user.Email,
                    user.FullName,
                    GlobalRole = normalizedRole,
                    AssignedWarehouses = request.InitialAssignments?.Count ?? 0,
                    CreatedBy = actorUserId
                },
                ct);
        }

        var all = await GetAllAsync(ct);
        var createdDto = all.First(u => u.Id == user.Id);
        return new UserManagementResult<UserSummaryResponse>
        {
            Status = UserManagementStatus.Success,
            Data = createdDto
        };
    }

    public async Task<UserManagementResult<UserSummaryResponse>> ChangeGlobalRoleAsync(
        string targetUserId,
        UpdateUserGlobalRoleRequest request,
        string actorUserId,
        CancellationToken ct = default)
    {
        string normalizedRole = NormalizeRole(request.GlobalRole);
        if (!AllowedGlobalRoles.Contains(normalizedRole))
        {
            return new UserManagementResult<UserSummaryResponse>
            {
                Status = UserManagementStatus.InvalidRole,
                ErrorMessage = "Global role must be 'Employee' (Member) or 'Admin'."
            };
        }

        if (string.Equals(targetUserId, actorUserId, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(normalizedRole, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            return new UserManagementResult<UserSummaryResponse>
            {
                Status = UserManagementStatus.CannotModifySelf,
                ErrorMessage = "You cannot remove your own Admin role while signed in."
            };
        }

        var user = await _userManager.FindByIdAsync(targetUserId);
        if (user is null)
        {
            return new UserManagementResult<UserSummaryResponse>
            {
                Status = UserManagementStatus.NotFound,
                ErrorMessage = "User was not found."
            };
        }

        if (DemoAccountProtection.IsProtectedDemoEmail(user.Email, _configuration))
        {
            return new UserManagementResult<UserSummaryResponse>
            {
                Status = UserManagementStatus.CannotModifySelf,
                ErrorMessage = "The system role of a shared demo account cannot be changed."
            };
        }

        if (!await _roleManager.RoleExistsAsync(normalizedRole))
        {
            await _roleManager.CreateAsync(new IdentityRole(normalizedRole));
        }

        var currentRoles = await _userManager.GetRolesAsync(user);
        if (currentRoles.Count > 0)
        {
            await _userManager.RemoveFromRolesAsync(user, currentRoles);
        }
        await _userManager.AddToRoleAsync(user, normalizedRole);

        if (_auditLogService is not null)
        {
            await _auditLogService.LogAsync(
                "ChangeUserGlobalRole",
                "ApplicationUser",
                user.Id,
                null,
                new { user.Email, NewRole = normalizedRole, UpdatedBy = actorUserId },
                ct);
        }

        var all = await GetAllAsync(ct);
        return new UserManagementResult<UserSummaryResponse>
        {
            Status = UserManagementStatus.Success,
            Data = all.First(u => u.Id == user.Id)
        };
    }

    public async Task<UserManagementResult<UserSummaryResponse>> ChangeStatusAsync(
        string targetUserId,
        UpdateUserStatusRequest request,
        string actorUserId,
        CancellationToken ct = default)
    {
        if (string.Equals(targetUserId, actorUserId, StringComparison.OrdinalIgnoreCase) && !request.IsActive)
        {
            return new UserManagementResult<UserSummaryResponse>
            {
                Status = UserManagementStatus.CannotModifySelf,
                ErrorMessage = "You cannot deactivate your own Admin account."
            };
        }

        var user = await _userManager.FindByIdAsync(targetUserId);
        if (user is null)
        {
            return new UserManagementResult<UserSummaryResponse>
            {
                Status = UserManagementStatus.NotFound,
                ErrorMessage = "User was not found."
            };
        }

        if (DemoAccountProtection.IsProtectedDemoEmail(user.Email, _configuration))
        {
            return new UserManagementResult<UserSummaryResponse>
            {
                Status = UserManagementStatus.CannotModifySelf,
                ErrorMessage = "Shared demo accounts cannot be deactivated or modified."
            };
        }

        user.IsActive = request.IsActive;
        await _userManager.UpdateAsync(user);

        if (_auditLogService is not null)
        {
            await _auditLogService.LogAsync(
                request.IsActive ? "ActivateUser" : "DeactivateUser",
                "ApplicationUser",
                user.Id,
                null,
                new { user.Email, user.IsActive, UpdatedBy = actorUserId },
                ct);
        }

        var all = await GetAllAsync(ct);
        return new UserManagementResult<UserSummaryResponse>
        {
            Status = UserManagementStatus.Success,
            Data = all.First(u => u.Id == user.Id)
        };
    }

    private static string NormalizeRole(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return "Employee";
        var trimmed = role.Trim();
        if (trimmed.Equals("Member", StringComparison.OrdinalIgnoreCase)) return "Employee";
        if (trimmed.Equals("Admin", StringComparison.OrdinalIgnoreCase)) return "Admin";
        if (trimmed.Equals("Employee", StringComparison.OrdinalIgnoreCase)) return "Employee";
        if (trimmed.Equals("WarehouseManager", StringComparison.OrdinalIgnoreCase)) return "WarehouseManager";
        return trimmed;
    }
}
