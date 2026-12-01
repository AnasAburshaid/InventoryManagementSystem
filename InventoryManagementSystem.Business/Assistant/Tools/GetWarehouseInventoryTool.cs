using System.Text.Json;
using InventoryManagementSystem.Business.Assistant.Security;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagementSystem.Business.Assistant.Tools;

public class GetWarehouseInventoryTool : IAssistantTool
{
    private readonly InventoryDbContext _context;

    public GetWarehouseInventoryTool(InventoryDbContext context)
    {
        _context = context;
    }

    public string Name => "get_warehouse_inventory";

    public string Description => "Get current on-hand stock and inventory valuations for warehouses and products. Supports querying a specific warehouse, product, finding which warehouse holds the highest stock/valuation, or discovering zero-stock categories and products (include_zero_stock: true).";

    public object ParametersSchema => new
    {
        type = "object",
        properties = new
        {
            warehouse_name_or_id = new { type = "string", description = "Optional warehouse name or UUID to check" },
            product_name_or_sku = new { type = "string", description = "Optional product name or SKU to check" },
            include_zero_stock = new { type = "boolean", description = "Set to true to also list eligible zero-stock products and categories in the warehouse." }
        }
    };

    public async Task<string> ExecuteAsync(JsonElement arguments, AssistantSecurityContext securityContext, CancellationToken ct = default)
    {
        string? warehouseInput = arguments.TryGetProperty("warehouse_name_or_id", out var w) ? w.GetString() : null;
        string? productInput = arguments.TryGetProperty("product_name_or_sku", out var p) ? p.GetString() : null;
        bool includeZeroStock = arguments.TryGetProperty("include_zero_stock", out var z) && z.ValueKind == JsonValueKind.True;

        var scope = AssistantWarehouseScope.Warehouses(_context, securityContext, WarehouseAssignmentRole.Employee, activeOnly: true);
        var (warehouses, error) = await AssistantWarehouseScope.ResolveAsync(scope, warehouseInput, ct);
        if (error is not null)
            return error;
        if (warehouses.Count == 0 && !AssistantWarehouseScope.IsAdmin(securityContext))
            return AssistantWarehouseScope.NoWarehouseAssignments;

        var targetWarehouseIds = warehouses.Select(warehouse => warehouse.Id).ToList();

        // Resolve product filter if provided
        Guid? targetProductId = null;
        string? targetProductName = null;
        if (!string.IsNullOrWhiteSpace(productInput))
        {
            var pLower = productInput.Trim().ToLower();
            var prod = await _context.Products
                .AsNoTracking()
                .FirstOrDefaultAsync(pr => pr.Name.ToLower().Contains(pLower) || pr.Sku.ToLower().Contains(pLower), ct);

            if (prod != null)
            {
                targetProductId = prod.Id;
                targetProductName = prod.Name;
            }
            else
            {
                return $"Product '{productInput}' was not found.";
            }
        }

        // Calculate ledger-based stock
        var movementQuery = _context.StockMovements
            .AsNoTracking()
            .Where(m => targetWarehouseIds.Contains(m.WarehouseId));

        if (targetProductId.HasValue)
        {
            movementQuery = movementQuery.Where(m => m.ProductId == targetProductId.Value);
        }

        var allStockGrouping = await movementQuery
            .GroupBy(m => new { m.WarehouseId, m.ProductId })
            .Select(g => new
            {
                g.Key.WarehouseId,
                g.Key.ProductId,
                CurrentStock = g.Sum(m =>
                    (m.Type == StockMovementType.Purchase || m.Type == StockMovementType.AdjustmentIn || m.Type == StockMovementType.TransferIn)
                        ? m.Quantity
                        : -m.Quantity)
            })
            .ToListAsync(ct);

        var stockGrouping = allStockGrouping.Where(s => s.CurrentStock > 0).ToList();
        var warehousesDict = warehouses.ToDictionary(wh => wh.Id);

        if (includeZeroStock)
        {
            var restrictedWarehouses = targetWarehouseIds
                .Where(id => !warehousesDict[id].CanAcceptAllCategories)
                .ToList();
            var allowedCategoriesByWarehouse = restrictedWarehouses.Count == 0
                ? new Dictionary<Guid, HashSet<Guid>>()
                : (await _context.WarehouseCategoryRestrictions.AsNoTracking()
                    .Where(r => restrictedWarehouses.Contains(r.WarehouseId))
                    .ToListAsync(ct))
                    .GroupBy(r => r.WarehouseId)
                    .ToDictionary(g => g.Key, g => g.Select(r => r.CategoryId).ToHashSet());

            var activeProductsQuery = _context.Products.AsNoTracking()
                .Include(pr => pr.Category)
                .Include(pr => pr.UnitOfMeasure)
                .Where(pr => pr.IsActive && pr.Category.IsActive);
            if (targetProductId.HasValue)
                activeProductsQuery = activeProductsQuery.Where(pr => pr.Id == targetProductId.Value);

            var activeProducts = await activeProductsQuery.OrderBy(pr => pr.Category.Name).ThenBy(pr => pr.Sku).ToListAsync(ct);
            var stockLookup = allStockGrouping.ToDictionary(s => (s.WarehouseId, s.ProductId), s => s.CurrentStock);

            var zeroStockItems = new List<object>();
            var zeroStockCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var wh in warehouses)
            {
                var allowedCats = wh.CanAcceptAllCategories
                    ? null
                    : allowedCategoriesByWarehouse.GetValueOrDefault(wh.Id);

                foreach (var prod in activeProducts)
                {
                    if (allowedCats != null && !allowedCats.Contains(prod.CategoryId))
                        continue;

                    var current = stockLookup.GetValueOrDefault((wh.Id, prod.Id), 0m);
                    if (current <= 0m)
                    {
                        var catName = prod.Category?.Name ?? "Uncategorized";
                        zeroStockCategories.Add(catName);
                        if (zeroStockItems.Count < 30)
                        {
                            zeroStockItems.Add(new
                            {
                                WarehouseName = wh.Name,
                                Category = catName,
                                ProductName = prod.Name,
                                SKU = prod.Sku,
                                Stock = 0m,
                                Unit = prod.UnitOfMeasure?.Code ?? "Units"
                            });
                        }
                    }
                }
            }

            if (stockGrouping.Count == 0 && zeroStockItems.Count == 0)
            {
                return "No eligible active inventory or zero-stock products were found in the specified authorized warehouses.";
            }

            var positiveIds = stockGrouping.Select(s => s.ProductId).Distinct().ToList();
            var positiveProducts = await _context.Products.AsNoTracking()
                .Include(pr => pr.UnitOfMeasure)
                .Where(pr => positiveIds.Contains(pr.Id))
                .ToDictionaryAsync(pr => pr.Id, ct);

            var positiveRows = stockGrouping
                .OrderByDescending(s => s.CurrentStock)
                .Take(25)
                .Select(s =>
                {
                    var prod = positiveProducts.GetValueOrDefault(s.ProductId);
                    var wh = warehousesDict.GetValueOrDefault(s.WarehouseId);
                    var unitPrice = prod?.SellingPrice ?? 0;
                    return new
                    {
                        WarehouseName = wh?.Name ?? "Unknown",
                        WarehouseCode = wh?.Code ?? "-",
                        ProductName = prod?.Name ?? "Unknown",
                        SKU = prod?.Sku ?? "-",
                        Stock = s.CurrentStock,
                        Unit = prod?.UnitOfMeasure?.Name ?? "Units",
                        UnitPrice = unitPrice,
                        EstimatedValuation = s.CurrentStock * unitPrice
                    };
                })
                .ToList();

            return JsonSerializer.Serialize(new
            {
                AuthorizedWarehousesIncluded = targetWarehouseIds.Select(id => warehousesDict.GetValueOrDefault(id)?.Name).Where(n => n != null).ToList(),
                TotalStockEntries = positiveRows.Count,
                TotalEstimatedValuation = positiveRows.Sum(r => r.EstimatedValuation),
                Inventory = positiveRows,
                ZeroStockCategories = zeroStockCategories.OrderBy(c => c).ToList(),
                ZeroStockItems = zeroStockItems
            });
        }

        if (stockGrouping.Count == 0)
        {
            return targetProductId.HasValue
                ? $"Product '{targetProductName}' has 0 stock across the requested authorized warehouses."
                : "No positive inventory found in the specified authorized warehouses.";
        }

        var productIds = stockGrouping.Select(s => s.ProductId).Distinct().ToList();
        var productsDict = await _context.Products
            .AsNoTracking()
            .Include(p => p.UnitOfMeasure)
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);

        var inventoryRows = stockGrouping
            .OrderByDescending(s => s.CurrentStock)
            .Take(25)
            .Select(s =>
            {
                var prod = productsDict.GetValueOrDefault(s.ProductId);
                var wh = warehousesDict.GetValueOrDefault(s.WarehouseId);
                var unitPrice = prod?.SellingPrice ?? 0;
                var totalValuation = s.CurrentStock * unitPrice;

                return new
                {
                    WarehouseName = wh?.Name ?? "Unknown",
                    WarehouseCode = wh?.Code ?? "-",
                    ProductName = prod?.Name ?? "Unknown",
                    SKU = prod?.Sku ?? "-",
                    Stock = s.CurrentStock,
                    Unit = prod?.UnitOfMeasure?.Name ?? "Units",
                    UnitPrice = unitPrice,
                    EstimatedValuation = totalValuation
                };
            })
            .ToList();

        decimal totalValueAcrossResults = inventoryRows.Sum(r => r.EstimatedValuation);

        return JsonSerializer.Serialize(new
        {
            AuthorizedWarehousesIncluded = targetWarehouseIds.Select(id => warehousesDict.GetValueOrDefault(id)?.Name).Where(n => n != null).ToList(),
            TotalStockEntries = inventoryRows.Count,
            TotalEstimatedValuation = totalValueAcrossResults,
            Inventory = inventoryRows
        });
    }
}
