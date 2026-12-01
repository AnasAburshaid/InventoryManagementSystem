using System.Security.Claims;
using InventoryManagementSystem.Business.WarehouseAssignments.Services;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.Http;

namespace InventoryManagementSystem.Business.Orders;

internal sealed class OrderWarehouseScope(InventoryDbContext context, IHttpContextAccessor accessor)
{
    private readonly WarehouseAccess _access = new(context);

    private ClaimsPrincipal User => accessor.HttpContext?.User ?? new ClaimsPrincipal();
    private CancellationToken RequestAborted => accessor.HttpContext?.RequestAborted ?? default;

    public Task<bool> CanReadAsync(Guid warehouseId) =>
        _access.CanAccessAsync(User, warehouseId, WarehouseAssignmentRole.Employee, RequestAborted);

    public Task<bool> CanWriteAsync(Guid warehouseId) =>
        _access.CanAccessAsync(User, warehouseId, WarehouseAssignmentRole.Supervisor, RequestAborted);

    public IQueryable<PurchaseOrder> PurchaseOrders()
    {
        var user = User;
        var warehouses = _access.AssignedWarehouseIds(user, WarehouseAssignmentRole.Employee);
        return user.Identity?.IsAuthenticated == true && WarehouseAccess.IsAdmin(user)
            ? context.PurchaseOrders
            : context.PurchaseOrders.Where(order => warehouses.Contains(order.WarehouseId));
    }

    public IQueryable<SalesOrder> SalesOrders()
    {
        var user = User;
        var warehouses = _access.AssignedWarehouseIds(user, WarehouseAssignmentRole.Employee);
        return user.Identity?.IsAuthenticated == true && WarehouseAccess.IsAdmin(user)
            ? context.SalesOrders
            : context.SalesOrders.Where(order => warehouses.Contains(order.WarehouseId));
    }

    public IQueryable<PurchaseOrderLine> PurchaseOrderLines()
    {
        var orders = PurchaseOrders().Select(order => order.Id);
        return context.PurchaseOrderLines.Where(line => orders.Contains(line.PurchaseOrderId));
    }

    public IQueryable<SalesOrderLine> SalesOrderLines()
    {
        var orders = SalesOrders().Select(order => order.Id);
        return context.SalesOrderLines.Where(line => orders.Contains(line.SalesOrderId));
    }
}
