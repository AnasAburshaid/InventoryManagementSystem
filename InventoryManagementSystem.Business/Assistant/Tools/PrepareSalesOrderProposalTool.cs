using System.Text.Json;
using InventoryManagementSystem.Business.Assistant.Security;
using InventoryManagementSystem.Business.SalesOrders.Agent;

namespace InventoryManagementSystem.Business.Assistant.Tools;

public sealed class PrepareSalesOrderProposalTool(SalesOrderProposalService proposals) : IAssistantTool
{
    public string Name => "prepare_sales_order_proposal";

    public string Description => "Prepare a sales order proposal for user review and explicit approval (never creates or fulfills an order directly). Requires warehouse and product; customer and quantity are optional.";

    public object ParametersSchema => new
    {
        type = "object",
        required = new[] { "warehouse", "product" },
        properties = new
        {
            warehouse = new { type = "string", description = "Warehouse name, code, or ID." },
            product = new { type = "string", description = "Product name, SKU, or ID." },
            customer = new { type = "string", description = "Optional customer name, email, or ID." },
            quantity = new { type = "integer", description = "Optional positive whole-number quantity (defaults to 1)." }
        }
    };

    public async Task<string> ExecuteAsync(JsonElement arguments, AssistantSecurityContext securityContext, CancellationToken ct = default)
    {
        if (securityContext.Principal is null)
            return JsonSerializer.Serialize(new { message = "Authenticated warehouse access is required." });
        if (securityContext.SalesOrderProposals.Count >= 5)
            return JsonSerializer.Serialize(new { message = "The maximum number of sales order proposals for this turn has been reached." });

        var result = await proposals.PrepareAsync(
            securityContext.Principal,
            Read(arguments, "warehouse"),
            Read(arguments, "customer"),
            Read(arguments, "product"),
            ReadPositiveInt(arguments, "quantity"),
            ct);

        securityContext.SalesOrderProposals.AddRange(result.Proposals);

        return JsonSerializer.Serialize(new
        {
            count = result.Proposals.Count,
            proposals = result.Proposals.Select(p => new
            {
                warehouse = p.WarehouseName,
                customer = p.CustomerName,
                lines = p.Lines.Select(l => new { l.Sku, l.ProductName, l.UnitCode, l.OnHand, l.Quantity, l.UnitPrice })
            }),
            warnings = result.Warnings,
            message = result.Proposals.Count == 0
                ? "No sales order draft was created. Explain what needs clarification."
                : "The user can review the sales order proposal in the interface and click 'Approve and create draft'. No draft has been created yet."
        });
    }

    private static string Read(JsonElement arguments, string name) =>
        arguments.ValueKind == JsonValueKind.Object && arguments.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: <= 200 } text
                ? text : string.Empty;

    private static int? ReadPositiveInt(JsonElement arguments, string name)
    {
        if (arguments.ValueKind != JsonValueKind.Object || !arguments.TryGetProperty(name, out var value))
            return null;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var qty) && qty > 0m)
            return (int)decimal.Ceiling(qty);
        if (value.ValueKind == JsonValueKind.String && decimal.TryParse(value.GetString(), out var parsed) && parsed > 0m)
            return (int)decimal.Ceiling(parsed);
        return null;
    }
}
