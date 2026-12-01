using System;
using System.Threading.Tasks;
using InventoryManagementSystem.Business.Analytics.DTOs;
using InventoryManagementSystem.Business.AuditLogs.DTOs;
using InventoryManagementSystem.Business.AuditLogs.Services;
using InventoryManagementSystem.Business.WarehouseAssignments.Services;
using InventoryManagementSystem.DataAccess.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagementSystem.API.Controllers;

[ApiController]
[Route("api/audit-logs")]
[Authorize]
public class AuditLogsController : ControllerBase
{
    private readonly IAuditLogService _auditLogService;
    private readonly WarehouseAccess _warehouseAccess;

    public AuditLogsController(
        IAuditLogService auditLogService,
        WarehouseAccess warehouseAccess)
    {
        _auditLogService = auditLogService;
        _warehouseAccess = warehouseAccess;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<AuditLogResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<AuditLogResponse>>> GetLogs([FromQuery] AuditLogFilter filter)
    {
        var isAdmin = WarehouseAccess.IsAdmin(User);
        if (!isAdmin)
        {
            var allowed = await _warehouseAccess.AssignedWarehouseIds(User, WarehouseAssignmentRole.Supervisor)
                .ToListAsync(HttpContext.RequestAborted);
            if (allowed.Count == 0 || (filter.WarehouseId is Guid warehouseId && !allowed.Contains(warehouseId)))
                return Forbid();

            filter.AllowedWarehouseIds = allowed;
        }

        var result = await _auditLogService.GetAuditLogsAsync(filter);
        if (!isAdmin)
        {
            foreach (var log in result.Items.Where(log => log.Action == "TransferStock"))
                log.Details = null;
        }
        return Ok(result);
    }
}
