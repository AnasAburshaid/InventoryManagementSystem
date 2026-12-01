using InventoryManagementSystem.Business.WarehouseAssignments.Services;
using Microsoft.AspNetCore.Authorization;

namespace InventoryManagementSystem.API.Authorization;

public class WarehouseRoleHandler(IHttpContextAccessor httpContextAccessor, WarehouseAccess warehouseAccess)
    : AuthorizationHandler<WarehouseRoleRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, WarehouseRoleRequirement requirement)
    {
        if (WarehouseAccess.IsAdmin(context.User))
        {
            context.Succeed(requirement);
            return;
        }

        var httpContext = httpContextAccessor.HttpContext;
        if (httpContext is null || !Guid.TryParse(httpContext.GetRouteValue("warehouseId")?.ToString(), out var warehouseId))
            return;

        if (await warehouseAccess.CanAccessAsync(context.User, warehouseId, requirement.MinimumRole, httpContext.RequestAborted))
            context.Succeed(requirement);
    }
}
