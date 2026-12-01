using System.Text.Json;
using InventoryManagementSystem.Business.Assistant.Security;
using InventoryManagementSystem.Business.PurchaseOrders.Agent;

namespace InventoryManagementSystem.Business.Assistant.Tools;

public sealed class PreparePurchaseOrderProposalTool(PurchaseOrderProposalService proposals) : IAssistantTool
{
    public string Name => "prepare_purchase_order_proposal";
    public string Description => "Prepare purchase order proposals for user review and approval (never creates actual orders). For zero/low stock requests, inspect warehouse inventory first with get_warehouse_inventory (include_zero_stock: true) and never guess a category. You may omit category/product when stock_criterion is zero or low to discover eligible products across the warehouse.";
    public object ParametersSchema => new
    {
        type = "object",
        required = new[] { "warehouse", "stock_criterion" },
        properties = new
        {
            warehouse = new { type = "string", description = "Warehouse name, code, or ID from the user's request." },
            category = new { type = "string", description = "Optional active category name or ID. Never guess a category that was not verified in inventory." },
            product = new { type = "string", description = "Optional exact product name, SKU, or ID." },
            quantity = new { type = "integer", description = "Optional positive whole-number quantity requested by the user." },
            max_proposals = new { type = "integer", description = "Optional maximum number of distinct proposals to prepare (e.g. 2 when the user asks for 2 proposals)." },
            stock_criterion = new { type = "string", @enum = new[] { "zero", "low", "requested" },
                description = "Use zero or low for a stock filter, or requested for a named product with no stock filter." }
        }
    };

    public async Task<string> ExecuteAsync(JsonElement arguments, AssistantSecurityContext securityContext, CancellationToken ct = default)
    {
        if (securityContext.Principal is null)
            return JsonSerializer.Serialize(new { message = "Authenticated warehouse access is required." });
        if (securityContext.PurchaseOrderProposals.Count >= 5)
            return JsonSerializer.Serialize(new { message = "The maximum number of proposals for this turn has been reached." });

        var result = await proposals.PrepareAsync(securityContext.Principal,
            Read(arguments, "warehouse"), Read(arguments, "category"), Read(arguments, "product"),
            Read(arguments, "stock_criterion"), ct, ReadPositiveInt(arguments, "quantity"), ReadPositiveInt(arguments, "max_proposals"));

        securityContext.PurchaseOrderProposals.AddRange(result.Proposals);
        return JsonSerializer.Serialize(new
        {
            count = result.Proposals.Count,
            proposals = result.Proposals.Select(proposal => new
            {
                warehouse = proposal.WarehouseName,
                supplier = proposal.SupplierName,
                lines = proposal.Lines.Select(line => new { line.Sku, line.UnitCode, line.CatalogPrice, line.Quantity })
            }),
            warnings = result.Warnings,
            message = result.Proposals.Count == 0
                ? "No draft was created. Explain what needs clarification."
                : "The user can review the structured proposals in the interface. No draft was created. Direct the user to the approval card."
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

