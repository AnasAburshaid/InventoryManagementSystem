using System;
using System.Threading.Tasks;
using InventoryManagementSystem.Business.Analytics.DTOs;
using InventoryManagementSystem.Business.Analytics.Services;
using InventoryManagementSystem.Business.WarehouseAssignments.Services;
using InventoryManagementSystem.DataAccess.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagementSystem.API.Controllers;

[ApiController]
[Authorize]
public class AnalyticsController : ControllerBase
{
    private readonly IAnalyticsService _analyticsService;
    private readonly WarehouseAccess _warehouseAccess;

    public AnalyticsController(IAnalyticsService analyticsService, WarehouseAccess warehouseAccess)
    {
        _analyticsService = analyticsService;
        _warehouseAccess = warehouseAccess;
    }

    /// <summary>
    /// Paginated, filterable movement history for a warehouse with server-side date presets.
    /// </summary>
    [Authorize(Policy = "RequireWarehouseSupervisor")]
    [HttpGet("api/warehouses/{warehouseId:guid}/movement-history")]
    [ProducesResponseType(typeof(PagedResult<WarehouseMovementHistoryItem>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<WarehouseMovementHistoryItem>>> GetWarehouseMovementHistory(
        Guid warehouseId,
        [FromQuery] WarehouseMovementHistoryFilter filter)
    {
        filter.WarehouseId = warehouseId;
        var visibleTransferWarehouses = WarehouseAccess.IsAdmin(User) ? null
            : await _warehouseAccess.AssignedWarehouseIds(User, WarehouseAssignmentRole.Supervisor)
                .ToArrayAsync(HttpContext.RequestAborted);
        var result = await _analyticsService.GetWarehouseMovementHistoryAsync(filter, visibleTransferWarehouses);
        return Ok(result);
    }

    /// <summary>
    /// Aggregate physical stock movements, net change vs gross volume for a selected period.
    /// </summary>
    [Authorize(Policy = "RequireWarehouseEmployee")]
    [HttpGet("api/warehouses/{warehouseId:guid}/activity-summary")]
    [ProducesResponseType(typeof(WarehouseActivitySummary), StatusCodes.Status200OK)]
    public async Task<ActionResult<WarehouseActivitySummary>> GetWarehouseActivitySummary(
        Guid warehouseId,
        [FromQuery] string? datePreset,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate)
    {
        var result = await _analyticsService.GetWarehouseActivitySummaryAsync(warehouseId, datePreset, fromDate, toDate);
        return Ok(result);
    }

    /// <summary>
    /// Current physical inventory for a warehouse with server-side pagination, stock alerts, and dormancy flags.
    /// </summary>
    [Authorize(Policy = "RequireWarehouseEmployee")]
    [HttpGet("api/warehouses/{warehouseId:guid}/inventory")]
    [ProducesResponseType(typeof(PagedResult<WarehouseInventoryItem>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<WarehouseInventoryItem>>> GetWarehouseInventory(
        Guid warehouseId,
        [FromQuery] WarehouseInventoryFilter filter)
    {
        filter.WarehouseId = warehouseId;
        var result = await _analyticsService.GetWarehouseInventoryAsync(filter);
        return Ok(result);
    }

    /// <summary>
    /// Complete warehouse analytics: activity throughput, top moving products, dormant inventory, low-stock alerts.
    /// </summary>
    [Authorize(Policy = "RequireWarehouseEmployee")]
    [HttpGet("api/warehouses/{warehouseId:guid}/analytics")]
    [ProducesResponseType(typeof(WarehouseAnalyticsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WarehouseAnalyticsResponse>> GetWarehouseAnalytics(
        Guid warehouseId,
        [FromQuery] string? datePreset,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate)
    {
        var result = await _analyticsService.GetWarehouseAnalyticsAsync(warehouseId, datePreset, fromDate, toDate);
        if (result == null)
            return NotFound(new { message = "Warehouse was not found." });

        return Ok(result);
    }

    /// <summary>
    /// Comprehensive supplier performance analytics: catalog breadth, preferred status, stock availability, historical fulfillment.
    /// </summary>
    [Authorize(Roles = "Admin")]
    [HttpGet("api/suppliers/{supplierId:guid}/analytics")]
    [ProducesResponseType(typeof(SupplierAnalyticsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SupplierAnalyticsResponse>> GetSupplierAnalytics(Guid supplierId)
    {
        var result = await _analyticsService.GetSupplierAnalyticsAsync(supplierId);
        if (result == null)
            return NotFound(new { message = "Supplier was not found." });

        return Ok(result);
    }
}
