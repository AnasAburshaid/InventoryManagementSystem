using System.Text.Json;
using InventoryManagementSystem.Business.Assistant.Security;
using InventoryManagementSystem.Business.Replenishment.Services;
using InventoryManagementSystem.DataAccess.Persistence;
using InventoryManagementSystem.DataAccess.Enums;

namespace InventoryManagementSystem.Business.Assistant.Tools;

public class GetLowStockAndReplenishmentTool : IAssistantTool
{
    private readonly InventoryDbContext _context;
    private readonly IReplenishmentService _replenishmentService;

    public GetLowStockAndReplenishmentTool(InventoryDbContext context, IReplenishmentService replenishmentService)
    {
        _context = context;
        _replenishmentService = replenishmentService;
    }

    public string Name => "get_low_stock_and_replenishment";

    public string Description => "Find products that have reached or fallen below their reorder points and view calculated replenishment suggestions for authorized warehouses.";

    public object ParametersSchema => new
    {
        type = "object",
        properties = new
        {
            warehouse_name_or_id = new { type = "string", description = "Optional warehouse name or UUID to check" }
        }
    };

    public async Task<string> ExecuteAsync(JsonElement arguments, AssistantSecurityContext securityContext, CancellationToken ct = default)
    {
        string? warehouseInput = arguments.TryGetProperty("warehouse_name_or_id", out var w) ? w.GetString() : null;

        var scope = AssistantWarehouseScope.Warehouses(_context, securityContext, WarehouseAssignmentRole.Employee, activeOnly: true);
        var (warehouses, error) = await AssistantWarehouseScope.ResolveAsync(scope, warehouseInput, ct);
        if (error is not null)
            return error;
        if (warehouses.Count == 0 && !AssistantWarehouseScope.IsAdmin(securityContext))
            return AssistantWarehouseScope.NoWarehouseAssignments;

        var allSuggestions = new List<object>();

        foreach (var warehouse in warehouses)
        {
            var suggestions = await _replenishmentService.GetSuggestionsAsync(warehouse.Id, true, ct);
            if (suggestions != null)
            {
                foreach (var item in suggestions)
                {
                    allSuggestions.Add(new
                    {
                        Warehouse = warehouse.Name,
                        ProductName = item.ProductName,
                        SKU = item.ProductSku,
                        CurrentStock = item.CurrentStock,
                        OnOrderStock = item.OnOrderStock,
                        EffectiveStock = item.EffectiveStock,
                        ReorderPoint = item.ReorderPoint,
                        TargetStockLevel = item.TargetStockLevel,
                        SuggestedQuantity = item.SuggestedQuantity,
                        PreferredSupplier = item.PreferredSupplierName ?? "None",
                        IsCriticallyLow = item.IsCriticallyLow
                    });
                }
            }
        }

        if (allSuggestions.Count == 0)
        {
            return "No products are currently below their reorder points in the authorized warehouses.";
        }

        return JsonSerializer.Serialize(new
        {
            TotalLowStockItems = allSuggestions.Count,
            Suggestions = allSuggestions.Take(25).ToList()
        });
    }
}
