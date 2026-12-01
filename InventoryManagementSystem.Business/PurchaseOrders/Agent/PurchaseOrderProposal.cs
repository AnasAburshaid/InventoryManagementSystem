using System.Globalization;
using System.Text.Json.Serialization;
using InventoryManagementSystem.Business.PurchaseOrders.DTOs;

namespace InventoryManagementSystem.Business.PurchaseOrders.Agent;

public sealed record PurchaseOrderProposal(
    Guid Id, int Revision, Guid WarehouseId, string WarehouseName,
    Guid SupplierId, string SupplierName, DateTimeOffset ExpiresAt,
    IReadOnlyList<ProposalLine> Lines, IReadOnlyList<ProposalSupplier> Suppliers,
    IReadOnlyList<string> Warnings, decimal? EstimatedTotal, string Token)
{
    public string? EstimatedTotalText => EstimatedTotal?.ToString(CultureInfo.InvariantCulture);
}

public sealed record ProposalSupplier(Guid Id, string Name);

public sealed record ProposalLine(
    Guid ProductId, Guid CategoryId, Guid UnitOfMeasureId, string UnitCode, string ProductName, string Sku,
    decimal OnHand, decimal Available, decimal Effective, decimal? ReorderPoint, decimal? TargetStock,
    decimal? MinimumOrder, decimal? SuggestedQuantity, decimal? Quantity, decimal? CatalogPrice, decimal? UnitPrice,
    string? PriceOverrideReason, decimal? SupplierAvailability, int? LeadTimeDays, string CategoryName = "")
{
    public decimal? Total => Quantity is decimal quantity && UnitPrice is decimal price
        && (price <= 1m || quantity <= decimal.MaxValue / price) ? quantity * price : null;
    public string? QuantityText => Quantity?.ToString(CultureInfo.InvariantCulture);
    public string? UnitPriceText => UnitPrice?.ToString(CultureInfo.InvariantCulture);
    public string? TotalText => Total?.ToString(CultureInfo.InvariantCulture);
}

public sealed record ProposalPreparation(
    IReadOnlyList<PurchaseOrderProposal> Proposals, IReadOnlyList<string> Warnings);

public sealed record ProposalTerms(Guid ProductId,
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] decimal? Quantity,
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] decimal? UnitPrice,
    string? PriceOverrideReason);

public sealed class ProposalActionRequest
{
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(65536)]
    public string Token { get; set; } = string.Empty;
}

public sealed class ProposalEditRequest
{
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(65536)]
    public string Token { get; set; } = string.Empty;
    public Guid? SupplierId { get; set; }
    public IReadOnlyList<ProposalTerms>? Lines { get; set; }
}

public sealed record ProposalActionResult(
    string Status, string? Message = null, PurchaseOrderProposal? Proposal = null,
    PurchaseOrderResponse? PurchaseOrder = null);

internal sealed record ProposalSnapshot(
    string OwnerId, string Criterion, PurchaseOrderProposal Proposal);

