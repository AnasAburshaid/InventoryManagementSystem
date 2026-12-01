using System.Security.Claims;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagementSystem.Business.WarehouseAssignments.Services;

public sealed class WarehouseAccess(InventoryDbContext context)
{
    public static bool IsAdmin(ClaimsPrincipal user) =>
        user.IsInRole("Admin") || user.HasClaim(ClaimTypes.Role, "Admin") || user.HasClaim("role", "Admin");

    public static string? UserId(ClaimsPrincipal user) =>
        user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user.FindFirst("sub")?.Value;

    public IQueryable<Guid> AssignedWarehouseIds(ClaimsPrincipal user, WarehouseAssignmentRole minimum)
    {
        var id = user.Identity?.IsAuthenticated == true ? UserId(user) : null;
        WarehouseAssignmentRole[] roles = minimum switch
        {
            WarehouseAssignmentRole.Employee => [WarehouseAssignmentRole.Employee, WarehouseAssignmentRole.Supervisor, WarehouseAssignmentRole.Manager],
            WarehouseAssignmentRole.Supervisor => [WarehouseAssignmentRole.Supervisor, WarehouseAssignmentRole.Manager],
            WarehouseAssignmentRole.Manager => [WarehouseAssignmentRole.Manager],
            _ => []
        };

        return context.WarehouseAssignments.AsNoTracking()
            .Where(assignment => id != null && assignment.UserId == id && assignment.IsActive && roles.Contains(assignment.Role)
                && assignment.Warehouse.IsActive)
            .Select(assignment => assignment.WarehouseId);
    }

    public Task<bool> CanAccessAsync(ClaimsPrincipal user, Guid warehouseId, WarehouseAssignmentRole minimum,
        CancellationToken ct = default) =>
        user.Identity?.IsAuthenticated == true && IsAdmin(user) ? Task.FromResult(true)
            : AssignedWarehouseIds(user, minimum).AnyAsync(id => id == warehouseId, ct);
}

