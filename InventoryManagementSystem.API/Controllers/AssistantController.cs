using System.Security.Claims;
using InventoryManagementSystem.Business.Assistant.DTOs;
using InventoryManagementSystem.Business.Assistant.Security;
using InventoryManagementSystem.Business.Assistant.Services;
using InventoryManagementSystem.Business.WarehouseAssignments.Services;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagementSystem.API.Controllers;

[Authorize]
[EnableRateLimiting("ai")]
[ApiController]
[Route("api/[controller]")]
public class AssistantController : ControllerBase
{
    private readonly IAssistantService _assistantService;
    private readonly InventoryDbContext _context;
    private readonly WarehouseAccess _warehouseAccess;

    public AssistantController(IAssistantService assistantService, InventoryDbContext context, WarehouseAccess warehouseAccess)
    {
        _assistantService = assistantService;
        _context = context;
        _warehouseAccess = warehouseAccess;
    }

    [HttpPost("chat")]
    public async Task<ActionResult<AssistantChatResponse>> Chat([FromBody] AssistantChatRequest request, CancellationToken ct)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Message))
        {
            return BadRequest(new { message = "Message is required." });
        }

        var securityContext = await GetSecurityContextAsync(ct);
        var response = await _assistantService.ProcessMessageAsync(request, securityContext, ct);
        response.Proposals = securityContext.PurchaseOrderProposals;
        response.SalesOrderProposals = securityContext.SalesOrderProposals;
        Response.Headers.CacheControl = "no-store";

        if (response.HasError)
        {
            return StatusCode(StatusCodes.Status502BadGateway, response);
        }

        return Ok(response);
    }

    [HttpPost("chat-stream")]
    public async Task ChatStream([FromBody] AssistantChatRequest request, CancellationToken ct)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Message))
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            await Response.WriteAsync("Message is required.", ct);
            return;
        }

        var securityContext = await GetSecurityContextAsync(ct);

        Response.ContentType = "text/event-stream";
        Response.Headers.Append("Cache-Control", "no-store");
        Response.Headers.Append("Connection", "keep-alive");
        Response.Headers.Append("X-Accel-Buffering", "no");

        try
        {
            await foreach (var evt in _assistantService.StreamMessageAsync(request, securityContext, ct))
            {
                var json = System.Text.Json.JsonSerializer.Serialize(evt, new System.Text.Json.JsonSerializerOptions
                {
                    PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
                    DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
                });

                await Response.WriteAsync($"event: {evt.Event}\ndata: {json}\n\n", ct);
                await Response.Body.FlushAsync(ct);
            }
        }
        catch (OperationCanceledException)
        {
            // Client closed stream or aborted
        }
        catch (Exception)
        {
            var errEvent = new AssistantStreamEvent
            {
                Event = "error",
                Error = "An unexpected error occurred while generating the response. Please try again."
            };
            var json = System.Text.Json.JsonSerializer.Serialize(errEvent, new System.Text.Json.JsonSerializerOptions
            {
                PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
            });
            await Response.WriteAsync($"event: error\ndata: {json}\n\n", CancellationToken.None);
            await Response.Body.FlushAsync(CancellationToken.None);
        }
    }

    private async Task<AssistantSecurityContext> GetSecurityContextAsync(CancellationToken ct)
    {
        var assignedIds = _warehouseAccess.AssignedWarehouseIds(User, WarehouseAssignmentRole.Employee);
        var assignedNames = await _context.Warehouses.AsNoTracking()
            .Where(warehouse => assignedIds.Contains(warehouse.Id))
            .ToDictionaryAsync(warehouse => warehouse.Id, warehouse => warehouse.Name, ct);

        return new AssistantSecurityContext
        {
            Principal = User,
            UserId = WarehouseAccess.UserId(User) ?? string.Empty,
            UserEmail = User.FindFirst(ClaimTypes.Email)?.Value ?? User.Identity?.Name,
            IsAdmin = WarehouseAccess.IsAdmin(User),
            AssignedWarehouseNames = assignedNames
        };
    }

    [HttpGet("suggested-prompts")]
    public async Task<ActionResult<List<string>>> GetSuggestedPrompts(CancellationToken ct)
    {
        if (WarehouseAccess.IsAdmin(User))
        {
            return Ok(new List<string>
            {
                "Which products will likely run out of stock in the next 30 days?",
                "Which products have increasing demand trends?",
                "Which products are currently below their reorder points?",
                "Which warehouse has the highest total inventory value?",
                "Show me the latest stock movements across all facilities.",
                "Summarize recent purchase orders and their statuses.",
                "Are there any open stock count sessions with discrepancies?",
                "Give me a summary of recent warehouse audit activities."
            });
        }

        var prompts = new List<string>
        {
            "Which products in my facility face stockout risk in 30 days?",
            "Which products in my assigned facility need replenishment?",
            "What is the current stock of our key products?",
            "Are there any stock count sessions in progress?",
            "Show recent purchase orders for my warehouse."
        };
        if (await _warehouseAccess.AssignedWarehouseIds(User, WarehouseAssignmentRole.Supervisor).AnyAsync(ct))
            prompts.Add("Show recent stock movements for my warehouse.");

        return Ok(prompts);
    }
}
