using System.Collections.Concurrent;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using InventoryManagementSystem.Business.SalesOrders.DTOs;
using InventoryManagementSystem.Business.SalesOrders.Services;
using InventoryManagementSystem.Business.WarehouseAssignments.Services;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagementSystem.Business.SalesOrders.Agent;

public sealed class SalesOrderProposalService(
    InventoryDbContext context,
    ISalesOrderService salesOrders,
    IDataProtectionProvider protection,
    TimeProvider clock)
{
    private readonly IDataProtector _protector = protection.CreateProtector("Inventory.SalesOrderProposal.v1");
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    private static readonly ConcurrentDictionary<Guid, SalesProposalState> Outcomes = new();

    private sealed class SalesProposalState
    {
        public int Revision { get; set; } = 1;
        public bool Cancelled { get; set; }
        public Guid? SalesOrderId { get; set; }
        public string? EditFingerprint { get; set; }
        public string? RevisionToken { get; set; }
        public SemaphoreSlim Gate { get; } = new(1, 1);
    }

    public async Task<SalesProposalPreparation> PrepareAsync(
        ClaimsPrincipal user,
        string warehouse,
        string? customer,
        string product,
        int? quantity,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(warehouse) || string.IsNullOrWhiteSpace(product))
            return new([], ["Specify both a warehouse and a product name or SKU for the sales order proposal."]);

        var qty = quantity is > 0 ? quantity.Value : 1;
        var warnings = new List<string>();

        var warehousesQuery = context.Warehouses.AsNoTracking().Where(w => w.IsActive);
        if (!WarehouseAccess.IsAdmin(user))
        {
            var userId = WarehouseAccess.UserId(user);
            if (string.IsNullOrWhiteSpace(userId))
                return new([], ["Authenticated warehouse access is required."]);

            var allowedIds = context.WarehouseAssignments.AsNoTracking()
                .Where(a => a.UserId == userId
                    && a.IsActive
                    && (a.Role == WarehouseAssignmentRole.Supervisor || a.Role == WarehouseAssignmentRole.Manager))
                .Select(a => a.WarehouseId);
            warehousesQuery = warehousesQuery.Where(w => allowedIds.Contains(w.Id));
        }

        var wTerm = warehouse.Trim();
        var hasWid = Guid.TryParse(wTerm, out var wid);
        var targetWarehouse = await warehousesQuery
            .FirstOrDefaultAsync(w =>
                (hasWid && w.Id == wid)
                || w.Name == wTerm
                || w.Code == wTerm
                || w.Name.Contains(wTerm), ct);

        if (targetWarehouse is null)
            return new([], [$"No accessible active warehouse matched '{wTerm}'."]);

        var pTerm = product.Trim();
        var hasPid = Guid.TryParse(pTerm, out var pid);
        var matchedProduct = await context.Products.AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.UnitOfMeasure)
            .Where(p => p.IsActive)
            .FirstOrDefaultAsync(p =>
                (hasPid && p.Id == pid)
                || p.Sku == pTerm
                || p.Name == pTerm
                || p.Name.Contains(pTerm)
                || p.Sku.Contains(pTerm), ct);

        if (matchedProduct is null)
            return new([], [$"No active product matched '{pTerm}'."]);

        if (!targetWarehouse.CanAcceptAllCategories)
        {
            var eligible = await context.WarehouseCategoryRestrictions.AsNoTracking()
                .AnyAsync(r => r.WarehouseId == targetWarehouse.Id && r.CategoryId == matchedProduct.CategoryId, ct);
            if (!eligible)
                return new([], [$"{matchedProduct.Name} ({matchedProduct.Sku}) belongs to a category not permitted in {targetWarehouse.Name}."]);
        }

        var onHand = await GetOnHandAsync(targetWarehouse.Id, matchedProduct.Id, ct);
        if (qty > onHand)
        {
            warnings.Add($"Requested quantity ({qty}) exceeds current on-hand stock ({onHand}) in {targetWarehouse.Name}. Draft creation is allowed, but dispatch will require sufficient stock.");
        }

        var activeCustomers = await context.Customers.AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .Select(c => new SalesProposalCustomer(c.Id, c.Name))
            .ToListAsync(ct);

        if (activeCustomers.Count == 0)
            return new([], ["No active customers exist in the system."]);

        SalesProposalCustomer? selectedCustomer = null;
        if (!string.IsNullOrWhiteSpace(customer))
        {
            var cTerm = customer.Trim();
            selectedCustomer = activeCustomers.FirstOrDefault(c =>
                (Guid.TryParse(cTerm, out var cid) && c.Id == cid)
                || string.Equals(c.Name, cTerm, StringComparison.OrdinalIgnoreCase)
                || c.Name.Contains(cTerm, StringComparison.OrdinalIgnoreCase));

            if (selectedCustomer is null)
            {
                warnings.Add($"No active customer matched '{cTerm}'. Please select a customer in the review card.");
            }
        }
        else
        {
            warnings.Add("Select the customer in the review card before approving.");
        }

        var whSellingPrice = await context.WarehouseProductSettings.AsNoTracking()
            .Where(s => s.WarehouseId == targetWarehouse.Id && s.ProductId == matchedProduct.Id && s.SellingPrice != null)
            .Select(s => s.SellingPrice)
            .FirstOrDefaultAsync(ct);

        var effectiveSellingPrice = whSellingPrice ?? matchedProduct.DefaultSellingPrice ?? matchedProduct.SellingPrice;

        var line = new SalesProposalLine(
            ProductId: matchedProduct.Id,
            CategoryId: matchedProduct.CategoryId,
            UnitCode: matchedProduct.UnitOfMeasure?.Code ?? "EA",
            ProductName: matchedProduct.Name,
            Sku: matchedProduct.Sku,
            OnHand: onHand,
            Quantity: qty,
            CatalogSellingPrice: effectiveSellingPrice,
            UnitPrice: effectiveSellingPrice,
            CategoryName: matchedProduct.Category?.Name ?? string.Empty);

        var ownerId = WarehouseAccess.UserId(user) ?? string.Empty;
        var proposal = Issue(
            ownerId,
            Guid.NewGuid(),
            1,
            targetWarehouse.Id,
            targetWarehouse.Name,
            selectedCustomer?.Id ?? Guid.Empty,
            selectedCustomer?.Name ?? "Select customer",
            [line],
            activeCustomers,
            warnings);

        return proposal is null
            ? new([], ["Could not issue the sales order proposal."])
            : new([proposal], warnings);
    }

    public async Task<SalesProposalActionResult> ActAsync(
        ClaimsPrincipal user,
        Guid warehouseId,
        Guid proposalId,
        string token,
        string action,
        SalesProposalEditRequest? edit,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token) || Read(token) is not { } snapshot)
            return new("invalid", "This proposal token is invalid.");

        var previous = snapshot.Proposal;
        if (previous.Id != proposalId || previous.WarehouseId != warehouseId)
            return new("invalid", "This proposal does not match the target warehouse or proposal ID.");
        if (!string.Equals(snapshot.OwnerId, WarehouseAccess.UserId(user), StringComparison.Ordinal))
            return new("forbidden", "This proposal belongs to another user.");

        var state = Outcomes.GetOrAdd(proposalId, _ => new SalesProposalState { Revision = previous.Revision });
        await state.Gate.WaitAsync(ct);
        try
        {
            var canAccess = WarehouseAccess.IsAdmin(user) || await context.WarehouseAssignments.AsNoTracking()
                .AnyAsync(a => a.WarehouseId == warehouseId
                    && a.UserId == snapshot.OwnerId
                    && a.IsActive
                    && (a.Role == WarehouseAssignmentRole.Supervisor || a.Role == WarehouseAssignmentRole.Manager), ct);
            if (!canAccess)
                return new("forbidden", "You no longer have sales order access to this warehouse.");

            if (state.SalesOrderId is Guid existingId)
            {
                if (action != "approve" || state.Revision != previous.Revision)
                    return new("stale", "This proposal has already been used.");
                var order = await salesOrders.GetByIdAsync(existingId);
                return order is null
                    ? new("stale", "The previously created draft sales order is no longer available.")
                    : new("approved", SalesOrder: order);
            }

            if (state.Cancelled)
                return action == "cancel" ? new("cancelled") : new("stale", "This proposal was cancelled.");

            var editFingerprint = action == "edit" && edit is not null
                ? Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { edit.CustomerId, edit.Lines })))
                : null;
            if (editFingerprint is not null && state.Revision == previous.Revision + 1
                && state.EditFingerprint == editFingerprint && state.RevisionToken is string editedToken
                && Read(editedToken)?.Proposal is { } recorded)
            {
                return recorded.ExpiresAt <= clock.GetUtcNow()
                    ? new("expired", "The edited proposal expired.")
                    : new("edited", Proposal: recorded with { Token = editedToken });
            }

            if (state.Revision != previous.Revision)
                return new("stale", "This proposal has been edited. Use the latest revision.");
            if (previous.ExpiresAt <= clock.GetUtcNow())
                return new("expired", "This proposal expired. Prepare a new one.");

            if (action == "cancel")
            {
                state.Cancelled = true;
                state.RevisionToken = null;
                return new("cancelled");
            }

            var customerId = action == "edit" ? edit?.CustomerId ?? previous.CustomerId : previous.CustomerId;
            var customerEntity = customerId != Guid.Empty
                ? await context.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == customerId && c.IsActive, ct)
                : null;

            var activeCustomers = await context.Customers.AsNoTracking()
                .Where(c => c.IsActive)
                .OrderBy(c => c.Name)
                .Select(c => new SalesProposalCustomer(c.Id, c.Name))
                .ToListAsync(ct);

            var editedLines = new List<SalesProposalLine>();
            var warnings = new List<string>();
            foreach (var line in previous.Lines)
            {
                var lineEdit = edit?.Lines?.FirstOrDefault(l => l.ProductId == line.ProductId);
                var nextQty = lineEdit?.Quantity ?? line.Quantity;
                var nextPrice = lineEdit?.UnitPrice ?? line.UnitPrice;
                if (nextQty <= 0 || nextQty != decimal.Truncate(nextQty))
                    return new("invalid", $"Quantity for {line.ProductName} must be a positive whole number.");
                if (nextPrice < 0)
                    return new("invalid", $"Unit price for {line.ProductName} cannot be negative.");

                var currentOnHand = await GetOnHandAsync(warehouseId, line.ProductId, ct);
                if (nextQty > currentOnHand)
                {
                    warnings.Add($"Requested quantity ({nextQty}) exceeds current on-hand stock ({currentOnHand}) in {previous.WarehouseName}.");
                }

                editedLines.Add(line with
                {
                    OnHand = currentOnHand,
                    Quantity = nextQty,
                    UnitPrice = nextPrice
                });
            }

            if (action == "edit")
            {
                if (customerId != Guid.Empty && customerEntity is null)
                    return new("invalid", "Selected customer is inactive or not found.");

                var nextRevision = checked(previous.Revision + 1);
                var updated = Issue(
                    snapshot.OwnerId,
                    proposalId,
                    nextRevision,
                    warehouseId,
                    previous.WarehouseName,
                    customerEntity?.Id ?? Guid.Empty,
                    customerEntity?.Name ?? "Select customer",
                    editedLines,
                    activeCustomers,
                    warnings);

                if (updated is null)
                    return new("invalid", "The edited proposal could not be serialized.");

                state.Revision = nextRevision;
                state.EditFingerprint = editFingerprint;
                state.RevisionToken = updated.Token;
                return new("edited", Proposal: updated);
            }

            if (customerEntity is null)
                return new("invalid", "Please select an active customer before approving this sales order proposal.");

            var created = await salesOrders.CreateAsync(new CreateSalesOrderRequest
            {
                CustomerId = customerEntity.Id,
                WarehouseId = warehouseId,
                Notes = $"Assistant sales proposal {proposalId:D} revision {previous.Revision}.",
                Lines = editedLines.Select(l => new CreateSalesOrderLineRequest
                {
                    ProductId = l.ProductId,
                    QuantityOrdered = l.Quantity,
                    UnitPrice = l.UnitPrice
                }).ToList()
            });

            if (created.Status != SalesOrderOperationStatus.Success || created.Data is null)
            {
                return new(
                    created.Status == SalesOrderOperationStatus.UnauthorizedActor ? "forbidden" : "invalid",
                    created.Message ?? "Failed to create draft sales order.");
            }

            state.SalesOrderId = created.Data.Id;
            return new("approved", SalesOrder: created.Data);
        }
        finally
        {
            state.Gate.Release();
        }
    }

    private async Task<decimal> GetOnHandAsync(Guid warehouseId, Guid productId, CancellationToken ct)
    {
        var movements = await context.StockMovements.AsNoTracking()
            .Where(m => m.WarehouseId == warehouseId && m.ProductId == productId)
            .Select(m => new { m.Type, m.Quantity })
            .ToListAsync(ct);

        decimal onHand = 0m;
        foreach (var m in movements)
        {
            onHand += m.Type is StockMovementType.Purchase or StockMovementType.AdjustmentIn or StockMovementType.TransferIn
                ? m.Quantity
                : -m.Quantity;
        }
        return onHand;
    }

    private SalesOrderProposal? Issue(
        string ownerId,
        Guid id,
        int revision,
        Guid warehouseId,
        string warehouseName,
        Guid customerId,
        string customerName,
        IReadOnlyList<SalesProposalLine> lines,
        IReadOnlyList<SalesProposalCustomer> customers,
        IReadOnlyList<string> warnings)
    {
        var total = lines.Sum(l => l.Total ?? 0m);
        var proposal = new SalesOrderProposal(
            id,
            revision,
            warehouseId,
            warehouseName,
            customerId,
            customerName,
            clock.GetUtcNow().Add(Lifetime),
            lines,
            customers,
            warnings,
            total,
            string.Empty);

        var token = _protector.Protect(JsonSerializer.Serialize(new SalesProposalSnapshot(ownerId, proposal)));
        return proposal with { Token = token };
    }

    private SalesProposalSnapshot? Read(string token)
    {
        try
        {
            return JsonSerializer.Deserialize<SalesProposalSnapshot>(_protector.Unprotect(token));
        }
        catch
        {
            return null;
        }
    }
}
