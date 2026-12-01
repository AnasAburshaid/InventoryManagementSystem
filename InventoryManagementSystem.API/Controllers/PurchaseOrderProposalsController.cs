using InventoryManagementSystem.Business.PurchaseOrders.Agent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InventoryManagementSystem.API.Controllers;

[ApiController]
[Authorize(Policy = "RequireWarehouseSupervisor")]
[Route("api/warehouses/{warehouseId:guid}/purchase-order-proposals/{proposalId:guid}")]
public sealed class PurchaseOrderProposalsController(PurchaseOrderProposalService proposals) : ControllerBase
{
    [HttpPost("approve")]
    public Task<ActionResult<ProposalActionResult>> Approve(Guid warehouseId, Guid proposalId,
        ProposalActionRequest request, CancellationToken ct) =>
        Act(warehouseId, proposalId, request.Token, "approve", null, ct);

    [HttpPost("cancel")]
    public Task<ActionResult<ProposalActionResult>> Cancel(Guid warehouseId, Guid proposalId,
        ProposalActionRequest request, CancellationToken ct) =>
        Act(warehouseId, proposalId, request.Token, "cancel", null, ct);

    [HttpPut]
    public Task<ActionResult<ProposalActionResult>> Edit(Guid warehouseId, Guid proposalId,
        ProposalEditRequest request, CancellationToken ct) =>
        Act(warehouseId, proposalId, request.Token, "edit", request, ct);

    private async Task<ActionResult<ProposalActionResult>> Act(
        Guid warehouseId, Guid proposalId, string token, string action, ProposalEditRequest? edit, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await proposals.ActAsync(User, warehouseId, proposalId, token, action, edit, ct);
        return result.Status switch
        {
            "approved" or "edited" or "cancelled" => Ok(result),
            "forbidden" => StatusCode(StatusCodes.Status403Forbidden, result),
            "stale" or "busy" => Conflict(result),
            "expired" => StatusCode(StatusCodes.Status410Gone, result),
            _ => BadRequest(result)
        };
    }
}

