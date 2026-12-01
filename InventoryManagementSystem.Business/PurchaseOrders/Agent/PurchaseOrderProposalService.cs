using System.Data;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using InventoryManagementSystem.Business.PurchaseOrders.DTOs;
using InventoryManagementSystem.Business.PurchaseOrders.Services;
using InventoryManagementSystem.Business.WarehouseAssignments.Services;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagementSystem.Business.PurchaseOrders.Agent;

public sealed class PurchaseOrderProposalService(
    InventoryDbContext context, PurchaseOrderProposalPlanner planner, IPurchaseOrderService purchaseOrders,
    IDataProtectionProvider protection, TimeProvider clock)
{
    private readonly IDataProtector _protector = protection.CreateProtector("Inventory.PurchaseOrderProposal.v1");
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    public async Task<ProposalPreparation> PrepareAsync(
        ClaimsPrincipal user, string warehouse, string? category, string? product, string criterion, CancellationToken ct,
        decimal? requestedQuantity = null, int? maxProposals = null)
    {
        if (criterion is not ("zero" or "low" or "requested") || string.IsNullOrWhiteSpace(warehouse))
            return new([], ["Specify a warehouse and the product or stock criteria for the purchase."]);
        if (criterion == "requested" && string.IsNullOrWhiteSpace(product))
            return new([], ["Specify an exact product name or SKU for a purchase without a stock filter."]);

        var allowAllEligible = string.IsNullOrWhiteSpace(category) && string.IsNullOrWhiteSpace(product) && criterion is "zero" or "low";
        var (target, products, warnings) = await planner.FindAsync(user, warehouse.Trim(), category?.Trim(), product?.Trim(), ct, allowAllEligible);
        if (target is null)
            return new([], warnings);

        var candidates = new List<(ProposalLine Line, List<SupplierProduct> Sources, Guid Selected)>();
        foreach (var item in products)
        {
            var line = await planner.CalculateAsync(target.Id, item, null, criterion, ct, requestedQuantity);
            if (line is null)
                continue;

            var sources = await planner.SourcesAsync(item, target.Id, ct);
            if (sources.Count == 0)
            {
                warnings.Add($"{item.Sku} has no eligible active supplier or is restricted at this warehouse.");
                continue;
            }

            var preferred = sources.FirstOrDefault(source => source.IsPreferred);
            var selected = preferred ?? (sources.Count == 1 ? sources[0] : null);
            if (selected is not null)
                line = (await planner.CalculateAsync(target.Id, item, selected, criterion, ct, requestedQuantity))!;
            if (line is not null)
                candidates.Add((line, sources, selected?.SupplierId ?? Guid.Empty));
        }

        var proposals = new List<PurchaseOrderProposal>();
        var groups = candidates.GroupBy(candidate => (
                candidate.Selected,
                SplitKey: candidate.Selected == Guid.Empty ? candidate.Line.ProductId : Guid.Empty))
            .ToList();

        if (maxProposals is > 1 && groups.Count == 1
            && candidates.Select(c => c.Line.CategoryId).Distinct().Count() > 1)
        {
            groups = candidates.GroupBy(candidate => (
                    candidate.Selected,
                    SplitKey: candidate.Line.CategoryId))
                .ToList();
        }

        if (maxProposals is > 0 && groups.Count > maxProposals.Value)
        {
            groups = groups.Take(maxProposals.Value).ToList();
        }

        if (maxProposals is > 1 && groups.Count > 0 && groups.Count < maxProposals.Value)
        {
            warnings.Add($"Only {groups.Count} distinct proposal(s) could be prepared from the eligible products and supplier relationships in {target.Name}.");
        }

        foreach (var group in groups)
        {
            var sources = group.First().Sources
                .Where(source => group.All(candidate => candidate.Sources.Any(link => link.SupplierId == source.SupplierId)))
                .Select(source => new ProposalSupplier(source.SupplierId, source.Supplier.Name)).ToArray();
            var supplier = sources.SingleOrDefault(option => option.Id == group.Key.Selected);
            var proposal = Issue(WarehouseAccess.UserId(user)!, criterion, Guid.NewGuid(), 1, target,
                supplier, group.Select(candidate => candidate.Line).ToArray(), sources, warnings);
            if (proposal is null)
                warnings.Add("The proposal is too large. Narrow the request to fewer products.");
            else
                proposals.Add(proposal);
        }

        if (proposals.Count == 0 && warnings.Count == 0)
            warnings.Add("No products match the stock criteria.");
        return new(proposals, warnings);
    }

    public async Task<ProposalActionResult> ActAsync(
        ClaimsPrincipal user, Guid warehouseId, Guid proposalId, string token, string action,
        ProposalEditRequest? edit, CancellationToken ct)
    {
        if (action is not ("edit" or "approve" or "cancel"))
            return new("invalid", "The proposal action is invalid.");
        var snapshot = Read(token);
        var previous = snapshot?.Proposal;
        if (snapshot is null || previous is null || previous.Id != proposalId || previous.WarehouseId != warehouseId)
            return new("invalid", "The proposal credential is invalid.");
        if (snapshot.OwnerId != WarehouseAccess.UserId(user))
            return new("forbidden", "This proposal belongs to another user.");
        if (!await planner.Warehouses(user).AnyAsync(w => w.Id == warehouseId, ct))
            return new("forbidden", "You do not have purchase order access to this warehouse.");

        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var resource = new SqlParameter("@resource", "PurchaseOrderProposal_" + proposalId.ToString("N"));
        var locked = new SqlParameter("@result", SqlDbType.Int) { Direction = ParameterDirection.Output };
        await context.Database.ExecuteSqlRawAsync(
            "EXEC @result = sys.sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000",
            new object[] { locked, resource }, ct);
        if (locked.Value is not int code || code < 0)
            return new("busy", "The proposal is being processed. Try again.");

        var warehouse = await planner.Warehouses(user).SingleOrDefaultAsync(w => w.Id == warehouseId, ct);
        if (warehouse is null)
            return new("forbidden", "You no longer have purchase order access to this warehouse.");

        var outcome = await context.PurchaseOrderProposalOutcomes.SingleOrDefaultAsync(row => row.Id == proposalId, ct);
        if (outcome?.PurchaseOrderId is Guid existing)
        {
            if (action != "approve" || outcome.Revision != previous.Revision)
                return new("stale", "This proposal has already been used.");

            var order = await purchaseOrders.GetByIdAsync(existing);
            return order is null ? new("stale", "The previously created draft is no longer available.")
                : new("approved", PurchaseOrder: order);
        }
        if (outcome?.Cancelled == true)
            return action == "cancel" ? new("cancelled") : new("stale", "This proposal was cancelled.");
        var editFingerprint = action == "edit" && edit is not null
            ? Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { edit.SupplierId, edit.Lines })))
            : null;
        if (editFingerprint is not null && outcome?.Revision == previous.Revision + 1
            && outcome.EditFingerprint == editFingerprint && outcome.RevisionToken is string editedToken
            && Read(editedToken)?.Proposal is { } recorded)
        {
            return recorded.ExpiresAt <= clock.GetUtcNow() ? new("expired", "The edited proposal expired.")
                : new("edited", Proposal: recorded with { Token = editedToken });
        }
        if ((outcome?.Revision ?? 1) != previous.Revision)
            return new("stale", "This proposal has been edited. Use the latest revision.");
        if (previous.ExpiresAt <= clock.GetUtcNow())
            return new("expired", "The proposal expired. Prepare a new one.");

        var entry = outcome ?? new PurchaseOrderProposalOutcome { Id = proposalId, Revision = previous.Revision };
        entry.UpdatedAt = clock.GetUtcNow();
        if (outcome is null)
            context.PurchaseOrderProposalOutcomes.Add(entry);
        if (action == "cancel")
        {
            entry.Cancelled = true;
            entry.RevisionToken = null;
            await context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return new("cancelled");
        }

        var supplierId = action == "edit" ? edit?.SupplierId ?? previous.SupplierId : previous.SupplierId;
        var edits = action == "edit" ? edit?.Lines : null;
        if (action == "edit" && edits is null && supplierId != previous.SupplierId)
            edits = previous.Lines.Select(line => new ProposalTerms(line.ProductId, line.Quantity, null, null)).ToArray();
        var resolved = await ResolveAsync(warehouse.Id, previous.Lines, supplierId, snapshot.Criterion,
            edits, ct);
        if (resolved.Error is not null)
            return new(action == "edit" ? "invalid" : "stale", resolved.Error);

        if (action == "edit")
        {
            var revision = checked(previous.Revision + 1);
            entry.Revision = revision;
            var updated = Issue(snapshot.OwnerId, snapshot.Criterion, proposalId, revision, warehouse,
                resolved.Supplier, resolved.Lines, resolved.Suppliers, previous.Warnings);
            if (updated is null)
                return new("invalid", "The edited proposal is too large. Prepare a smaller proposal.");
            entry.EditFingerprint = editFingerprint;
            entry.RevisionToken = updated.Token;
            await context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return new("edited", Proposal: updated);
        }

        if (resolved.Supplier is null || Estimate(resolved.Lines) is null)
            return new("invalid", "Choose a supplier and enter a valid quantity and price for every line. The estimated total must be representable.");
        if (warehouse.Name != previous.WarehouseName || resolved.Supplier.Name != previous.SupplierName
            || !resolved.Lines.SequenceEqual(previous.Lines))
            return new("stale", "Stock, replenishment settings, or supplier information changed. Review a refreshed proposal.");

        var overrides = resolved.Lines.Where(line => line.PriceOverrideReason is not null)
            .Select(line => $"{line.Sku}: {line.PriceOverrideReason}");
        var notes = $"Assistant proposal {proposalId:D} revision {previous.Revision}. " + string.Join("; ", overrides);
        var created = await purchaseOrders.CreateAsync(new CreatePurchaseOrderRequest
        {
            WarehouseId = warehouse.Id,
            SupplierId = supplierId,
            Notes = notes[..Math.Min(notes.Length, 1000)],
            Lines = resolved.Lines.Select(line => new CreatePurchaseOrderLineRequest
            {
                ProductId = line.ProductId, QuantityOrdered = line.Quantity!.Value, UnitCost = line.UnitPrice!.Value
            }).ToList()
        });
        if (created.Status != PurchaseOrderOperationStatus.Success || created.Data is null)
            return new("stale", created.Message ?? "The purchase order could not be created from this proposal.");

        entry.PurchaseOrderId = created.Data.Id;
        entry.RevisionToken = null;
        await context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new("approved", PurchaseOrder: created.Data);
    }

    private async Task<(List<ProposalLine> Lines, ProposalSupplier? Supplier, ProposalSupplier[] Suppliers, string? Error)> ResolveAsync(
        Guid warehouseId, IReadOnlyList<ProposalLine> oldLines, Guid supplierId, string criterion,
        IReadOnlyList<ProposalTerms>? edits, CancellationToken ct)
    {
        if (edits is not null && (edits.Count != oldLines.Count || edits.Any(line => line is null)
            || edits.Select(line => line.ProductId).Distinct().Count() != edits.Count
            || edits.Any(line => oldLines.All(old => old.ProductId != line.ProductId))))
            return ([], null, [], "The editable terms must match the proposal's products.");

        var lines = new List<ProposalLine>();
        List<ProposalSupplier>? suppliers = null;
        foreach (var old in oldLines)
        {
            var product = await context.Products.AsNoTracking().SingleOrDefaultAsync(
                p => p.Id == old.ProductId && p.IsActive && p.Category.IsActive, ct);
            if (product is null || product.CategoryId != old.CategoryId)
                return ([], null, [], "A product is no longer active in the requested category.");

            var sources = await planner.SourcesAsync(product, warehouseId, ct);
            var selected = sources.SingleOrDefault(link => link.SupplierId == supplierId);
            if (supplierId != Guid.Empty && selected is null)
                return ([], null, [], "The supplier is no longer eligible for all lines.");

            var current = await planner.CalculateAsync(warehouseId, product, selected, criterion, ct);
            if (current is null)
                return ([], null, [], "A product no longer meets the stock criteria.");

            suppliers = suppliers is null
                ? sources.Select(link => new ProposalSupplier(link.SupplierId, link.Supplier.Name)).ToList()
                : suppliers.Where(option => sources.Any(link => link.SupplierId == option.Id)).ToList();
            var terms = edits?.SingleOrDefault(line => line.ProductId == product.Id);
            var quantity = terms is null ? old.Quantity : terms.Quantity ?? current.SuggestedQuantity;
            var price = terms is null ? old.UnitPrice : terms.UnitPrice ?? current.CatalogPrice;
            var reason = (terms is null ? old.PriceOverrideReason : terms.PriceOverrideReason)?.Trim();
            if ((quantity is decimal qty && (qty <= 0 || qty > 999999999999999m || decimal.Truncate(qty) != qty))
                || (price is decimal cost && (cost < 0 || cost > 9999999999999999m || decimal.Round(cost, 2) != cost))
                || (price is not null && price != current.CatalogPrice && (string.IsNullOrWhiteSpace(reason) || reason.Length > 160)))
                return ([], null, [], "Use a positive whole-number quantity, a valid price, and a reason for a price override.");

            lines.Add(current with { Quantity = quantity, UnitPrice = price,
                PriceOverrideReason = price == current.CatalogPrice ? null : reason });
        }

        var options = suppliers?.ToArray() ?? [];
        return (lines, options.SingleOrDefault(option => option.Id == supplierId), options, null);
    }

    private PurchaseOrderProposal? Issue(string owner, string criterion, Guid id, int revision, Warehouse warehouse,
        ProposalSupplier? supplier, IReadOnlyList<ProposalLine> lines, IReadOnlyList<ProposalSupplier> suppliers,
        IReadOnlyList<string> warnings)
    {
        var proposal = new PurchaseOrderProposal(id, revision, warehouse.Id, warehouse.Name,
            supplier?.Id ?? Guid.Empty, supplier?.Name ?? "Choose a supplier", clock.GetUtcNow().Add(Lifetime),
            lines, suppliers.OrderByDescending(option => option.Id == supplier?.Id).Take(10).ToArray(), warnings.Take(10).ToArray(),
            Estimate(lines), string.Empty);

        var token = _protector.Protect(JsonSerializer.Serialize(new ProposalSnapshot(owner, criterion, proposal)));
        return token.Length <= 65536 ? proposal with { Token = token } : null;
    }

    private static decimal? Estimate(IEnumerable<ProposalLine> lines)
    {
        var total = 0m;
        foreach (var line in lines)
        {
            if (line.Total is not decimal subtotal || subtotal > decimal.MaxValue - total)
                return null;
            total += subtotal;
        }
        return total;
    }

    private ProposalSnapshot? Read(string token)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 65536)
            return null;

        try { return JsonSerializer.Deserialize<ProposalSnapshot>(_protector.Unprotect(token)); }
        catch (CryptographicException) { return null; }
        catch (JsonException) { return null; }
    }

}

