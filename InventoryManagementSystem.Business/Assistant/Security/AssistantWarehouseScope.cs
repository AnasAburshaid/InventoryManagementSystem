using InventoryManagementSystem.Business.WarehouseAssignments.Services;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagementSystem.Business.Assistant.Security;

internal static class AssistantWarehouseScope
{
    public const string NoMatchingWarehouse = "[AUTHORIZATION DENIED]: No matching authorized warehouse was found.";
    public const string NoWarehouseAssignments = "[AUTHORIZATION NOTICE]: You have no active warehouse assignments with the required role.";

    public static IQueryable<Warehouse> Warehouses(
        InventoryDbContext context, AssistantSecurityContext security, WarehouseAssignmentRole minimum, bool activeOnly = false)
    {
        var query = context.Warehouses.AsNoTracking();
        if (activeOnly)
            query = query.Where(warehouse => warehouse.IsActive);

        var user = security.AccessPrincipal;
        if (IsAdmin(security))
            return query;

        var assigned = new WarehouseAccess(context).AssignedWarehouseIds(user, minimum);
        return query.Where(warehouse => assigned.Contains(warehouse.Id));
    }

    public static bool IsAdmin(AssistantSecurityContext security) =>
        security.AccessPrincipal.Identity?.IsAuthenticated == true && WarehouseAccess.IsAdmin(security.AccessPrincipal);

    public static async Task<(List<Warehouse> Warehouses, string? Error)> ResolveAsync(
        IQueryable<Warehouse> scope, string? input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input))
            return (await scope.ToListAsync(ct), null);

        var value = input.Trim();
        List<Warehouse> matches;
        if (Guid.TryParse(value, out var id))
        {
            matches = await scope.Where(warehouse => warehouse.Id == id).ToListAsync(ct);
        }
        else
        {
            var lowerValue = value.ToLowerInvariant();
            matches = await scope.Where(warehouse => warehouse.Name.ToLower() == lowerValue || warehouse.Code.ToLower() == lowerValue)
                .Take(2).ToListAsync(ct);
            if (matches.Count == 0)
                matches = await scope.Where(warehouse => warehouse.Name.ToLower().Contains(lowerValue)).Take(2).ToListAsync(ct);
        }

        return matches.Count switch
        {
            0 => ([], NoMatchingWarehouse),
            1 => (matches, null),
            _ => ([], "More than one authorized warehouse matches. Specify the warehouse ID or exact code.")
        };
    }
}
