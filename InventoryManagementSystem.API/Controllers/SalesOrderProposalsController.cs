using InventoryManagementSystem.Business.SalesOrders.Agent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InventoryManagementSystem.API.Controllers;

[ApiController]
[Authorize(Policy = "RequireWarehouseSupervisor")]
[Route("api/warehouses/{warehouseId:guid}/sales-order-proposals/{proposalId:guid}")]
public sealed class SalesOrderProposalsController(SalesOrderProposalService proposals) : ControllerBase
{
    [HttpPost("approve")]
    public Task<ActionResult<SalesProposalActionResult>> Approve(
        Guid warehouseId, Guid proposalId, SalesProposalActionRequest request, CancellationToken ct) =>
        Act(warehouseId, proposalId, request.Token, "approve", null, ct);

    [HttpPost("cancel")]
    public Task<ActionResult<SalesProposalActionResult>> Cancel(
        Guid warehouseId, Guid proposalId, SalesProposalActionRequest request, CancellationToken ct) =>
        Act(warehouseId, proposalId, request.Token, "cancel", null, ct);

    [HttpPut]
    public Task<ActionResult<SalesProposalActionResult>> Edit(
        Guid warehouseId, Guid proposalId, SalesProposalEditRequest request, CancellationToken ct) =>
        Act(warehouseId, proposalId, request.Token, "edit", request, ct);

    private async Task<ActionResult<SalesProposalActionResult>> Act(
        Guid warehouseId, Guid proposalId, string token, string action, SalesProposalEditRequest? edit, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await proposals.ActAsync(User, warehouseId, proposalId, token, action, edit, ct);
        return result.Status switch
        {
            "approved" or "edited" or "cancelled" => Ok(result),
            "forbidden" => StatusCode(StatusCodes.Status403Forbidden, result),
            "stale" => Conflict(result),
            "expired" => StatusCode(StatusCodes.Status410Gone, result),
            _ => BadRequest(result)
        };
    }
}
