using System.Security.Claims;
using InventoryManagementSystem.Business.SalesOrders;
using InventoryManagementSystem.Business.Suppliers.Capabilities.Services;
using InventoryManagementSystem.Business.Suppliers.Stock.Services;
using InventoryManagementSystem.Business.WarehouseAssignments.Services;
using InventoryManagementSystem.Business.Warehouses.Restrictions.Services;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagementSystem.Business.PurchaseOrders.Agent;

public sealed class PurchaseOrderProposalPlanner(
    InventoryDbContext context, WarehouseAccess access, IWarehouseRestrictionService restrictions,
    ISupplierCapabilityService capabilities, ISupplierStockService supplierStock)
{
    private const int MaxProducts = 30;

    internal IQueryable<Warehouse> Warehouses(ClaimsPrincipal user)
    {
        var query = context.Warehouses.AsNoTracking().Where(w => w.IsActive);
        if (string.IsNullOrEmpty(WarehouseAccess.UserId(user)))
            return query.Where(_ => false);

        if (WarehouseAccess.IsAdmin(user))
            return query;

        var assigned = access.AssignedWarehouseIds(user, WarehouseAssignmentRole.Supervisor);
        return query.Where(w => assigned.Contains(w.Id));
    }

    internal async Task<(Warehouse? Warehouse, List<Product> Products, List<string> Warnings)> FindAsync(
        ClaimsPrincipal user, string warehouse, string? category, string? product, CancellationToken ct,
        bool allowAllEligible = false)
    {
        var warnings = new List<string>();
        var scope = Warehouses(user);
        var warehouseName = warehouse.ToLowerInvariant();
        var warehouses = await (Guid.TryParse(warehouse, out var id)
            ? scope.Where(w => w.Id == id)
            : scope.Where(w => w.Name.ToLower() == warehouseName || w.Code.ToLower() == warehouseName)).Take(2).ToListAsync(ct);
        if (warehouses.Count > 1)
            return (null, [], ["There is more than one authorized warehouse with that name. Select its warehouse ID."]);

        var target = warehouses.SingleOrDefault();
        if (target is null)
            return (null, [], ["Choose an active warehouse where you can create purchase orders."]);

        var query = context.Products.AsNoTracking().Include(p => p.Category).Where(p => p.IsActive && p.Category.IsActive);
        if (!string.IsNullOrWhiteSpace(category))
        {
            if (Guid.TryParse(category, out var categoryId))
                query = query.Where(p => p.CategoryId == categoryId);
            else
            {
                var fragment = category.ToLowerInvariant();
                var exact = await context.Categories.AsNoTracking()
                    .Where(c => c.IsActive && c.Name.ToLower() == fragment).Select(c => c.Id).Take(2).ToListAsync(ct);
                var matches = exact.Count != 0 ? exact : await context.Categories.AsNoTracking()
                    .Where(c => c.IsActive && c.Name.ToLower().Contains(fragment)).Select(c => c.Id).Take(2).ToListAsync(ct);
                if (matches.Count != 1)
                    return (target, [], ["Specify a single active product category."]);
                var match = matches[0];
                query = query.Where(p => p.CategoryId == match);
            }
        }

        if (!string.IsNullOrWhiteSpace(product))
        {
            if (Guid.TryParse(product, out var productId))
                query = query.Where(p => p.Id == productId);
            else
            {
                var name = product.ToLowerInvariant();
                var sku = await query.Where(p => p.Sku.ToLower() == name).Select(p => (Guid?)p.Id).SingleOrDefaultAsync(ct);
                query = sku.HasValue ? query.Where(p => p.Id == sku.Value) : query.Where(p => p.Name.ToLower() == name);
            }
        }
        else if (string.IsNullOrWhiteSpace(category))
        {
            if (!allowAllEligible)
                return (target, [], ["Specify a category, product name, or SKU."]);

            if (!target.CanAcceptAllCategories)
            {
                var allowedCategories = await context.WarehouseCategoryRestrictions.AsNoTracking()
                    .Where(r => r.WarehouseId == target.Id)
                    .Select(r => r.CategoryId)
                    .ToListAsync(ct);
                query = query.Where(p => allowedCategories.Contains(p.CategoryId));
            }
        }

        var products = await query.OrderBy(p => p.Category.Name).ThenBy(p => p.Sku).Take(MaxProducts + 1).ToListAsync(ct);
        if (!string.IsNullOrWhiteSpace(product) && products.Count > 1)
            return (target, [], ["More than one product has that name. Specify the exact SKU."]);
        if (products.Count > MaxProducts && !allowAllEligible)
            return (target, [], ["This category has more than 30 active products. Narrow the request to a product name or SKU."]);
        if (products.Count > MaxProducts)
            products = products.Take(MaxProducts).ToList();

        if (products.Count == 0)
            warnings.Add("No matching active products were found.");
        return (target, products, warnings);
    }

    internal async Task<List<SupplierProduct>> SourcesAsync(Product product, Guid warehouseId, CancellationToken ct)
    {
        var (eligible, _) = await restrictions.ValidateCategoryEligibilityAsync(warehouseId, product.CategoryId);
        if (!eligible)
            return [];

        var catalog = await context.SupplierProducts.AsNoTracking().Include(link => link.Supplier)
            .Where(link => link.ProductId == product.Id && link.IsActive && link.Supplier.IsActive)
            .OrderByDescending(link => link.IsPreferred).ThenBy(link => link.Supplier.Name).ThenBy(link => link.SupplierId)
            .ToListAsync(ct);
        var sources = new List<SupplierProduct>();
        foreach (var link in catalog)
        {
            if ((await capabilities.ValidateProductEligibilityAsync(link.SupplierId, product.Id)).isEligible)
                sources.Add(link);
        }
        return sources;
    }

    internal async Task<ProposalLine?> CalculateAsync(
        Guid warehouseId, Product product, SupplierProduct? source, string criterion, CancellationToken ct,
        decimal? requestedQuantity = null)
    {
        var stock = await context.StockMovements.AsNoTracking()
            .Where(m => m.WarehouseId == warehouseId && m.ProductId == product.Id)
            .SumAsync(m => (decimal?)(
                m.Type == StockMovementType.Purchase || m.Type == StockMovementType.AdjustmentIn || m.Type == StockMovementType.TransferIn
                    ? m.Quantity : -m.Quantity), ct) ?? 0m;

        var committed = await context.SalesOrderLines.AsNoTracking()
            .Where(l => l.ProductId == product.Id && l.SalesOrder.WarehouseId == warehouseId
                && (l.SalesOrder.Status == SalesOrderStatuses.Confirmed || l.SalesOrder.Status == SalesOrderStatuses.PartiallyFulfilled)
                && l.QuantityOrdered > l.QuantityFulfilled)
            .SumAsync(l => (decimal?)(l.QuantityOrdered - l.QuantityFulfilled), ct) ?? 0m;
        var incoming = await context.PurchaseOrderLines.AsNoTracking()
            .Where(l => l.ProductId == product.Id && l.PurchaseOrder.WarehouseId == warehouseId
                && (l.PurchaseOrder.Status == PurchaseOrderStatuses.Ordered || l.PurchaseOrder.Status == PurchaseOrderStatuses.PartiallyReceived)
                && l.QuantityOrdered > l.QuantityReceived)
            .SumAsync(l => (decimal?)(l.QuantityOrdered - l.QuantityReceived), ct) ?? 0m;
        var settings = await context.WarehouseProductSettings.AsNoTracking()
            .SingleOrDefaultAsync(s => s.IsActive && s.ProductId == product.Id && s.WarehouseId == warehouseId, ct);

        var available = Math.Max(0m, stock - committed);
        var effective = stock + incoming - committed;
        if (criterion == "zero" && available > 0m)
            return null;
        if (criterion == "low" && available > 0m
            && (settings is null || (available > settings.ReorderPoint && effective > settings.ReorderPoint)))
            return null;

        var needed = settings is null ? 0m : Math.Max(0m, settings.TargetStockLevel - effective);
        decimal? suggested = needed > 0m
            ? Math.Ceiling(Math.Max(needed, settings!.MinOrderQuantity))
            : (requestedQuantity is > 0m
                ? Math.Ceiling(Math.Max(requestedQuantity.Value, settings?.MinOrderQuantity ?? 0m))
                : (settings is not null && settings.MinOrderQuantity > 0m
                    ? Math.Ceiling(settings.MinOrderQuantity)
                    : null));

        if (suggested is null && criterion is "zero" or "low")
        {
            var since = DateTime.UtcNow.AddDays(-30);
            var recentOutbound = await context.StockMovements.AsNoTracking()
                .Where(m => m.WarehouseId == warehouseId && m.ProductId == product.Id
                    && m.CreatedAt >= since
                    && (m.Type == StockMovementType.Sale || m.Type == StockMovementType.TransferOut))
                .SumAsync(m => (decimal?)m.Quantity, ct) ?? 0m;
            suggested = recentOutbound > 0m ? Math.Ceiling(recentOutbound) : 1m;
        }
        decimal? price = source?.LastPurchasePrice is > 0 ? source.LastPurchasePrice : null;
        decimal? availability = null;

        if (source is not null && await context.SupplierStockMovements.AsNoTracking()
            .AnyAsync(m => m.ProductId == product.Id && m.SupplierId == source.SupplierId, ct))
            availability = (await supplierStock.GetProductStockSummaryAsync(source.SupplierId, product.Id))?.AvailableToPromiseQuantity;

        var unit = await context.UnitOfMeasures.AsNoTracking().SingleOrDefaultAsync(
            unit => unit.Id == product.UnitOfMeasureId && unit.IsActive, ct);
        if (unit is null)
            return null;

        var categoryName = product.Category?.Name
            ?? await context.Categories.AsNoTracking().Where(c => c.Id == product.CategoryId).Select(c => c.Name).SingleOrDefaultAsync(ct)
            ?? string.Empty;

        return new ProposalLine(product.Id, product.CategoryId, unit.Id, unit.Code, product.Name, product.Sku,
            stock, available, effective,
            settings?.ReorderPoint, settings?.TargetStockLevel, settings?.MinOrderQuantity,
            suggested, suggested, price, price, null, availability, source?.LeadTimeDays, categoryName);
    }
}

