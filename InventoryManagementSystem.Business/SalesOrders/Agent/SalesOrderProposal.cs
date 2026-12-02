using System.Globalization;
using System.Text.Json.Serialization;
using InventoryManagementSystem.Business.SalesOrders.DTOs;

namespace InventoryManagementSystem.Business.SalesOrders.Agent;

public sealed record SalesOrderProposal(
    Guid Id,
    int Revision,
    Guid WarehouseId,
    string WarehouseName,
    Guid CustomerId,
    string CustomerName,
    DateTimeOffset ExpiresAt,
    IReadOnlyList<SalesProposalLine> Lines,
    IReadOnlyList<SalesProposalCustomer> Customers,
    IReadOnlyList<string> Warnings,
    decimal? EstimatedTotal,
    string Token)
{
    public string? EstimatedTotalText => EstimatedTotal?.ToString(CultureInfo.InvariantCulture);
}

public sealed record SalesProposalCustomer(Guid Id, string Name);

public sealed record SalesProposalLine(
    Guid ProductId,
    Guid CategoryId,
    string UnitCode,
    string ProductName,
    string Sku,
    decimal OnHand,
    decimal Quantity,
    decimal CatalogSellingPrice,
    decimal UnitPrice,
    string CategoryName = "")
{
    public decimal? Total => UnitPrice <= 1m || Quantity <= decimal.MaxValue / UnitPrice
        ? Quantity * UnitPrice
        : null;
    public string? QuantityText => Quantity.ToString(CultureInfo.InvariantCulture);
    public string? UnitPriceText => UnitPrice.ToString(CultureInfo.InvariantCulture);
    public string? TotalText => Total?.ToString(CultureInfo.InvariantCulture);
}

public sealed record SalesProposalPreparation(
    IReadOnlyList<SalesOrderProposal> Proposals,
    IReadOnlyList<string> Warnings);

public sealed record SalesProposalTerms(
    Guid ProductId,
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] decimal? Quantity,
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] decimal? UnitPrice);

public sealed class SalesProposalActionRequest
{
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(65536)]
    public string Token { get; set; } = string.Empty;
}

public sealed class SalesProposalEditRequest
{
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(65536)]
    public string Token { get; set; } = string.Empty;
    public Guid? CustomerId { get; set; }
    public IReadOnlyList<SalesProposalTerms>? Lines { get; set; }
}

public sealed record SalesProposalActionResult(
    string Status,
    string? Message = null,
    SalesOrderProposal? Proposal = null,
    SalesOrderResponse? SalesOrder = null);

internal sealed record SalesProposalSnapshot(
    string OwnerId,
    SalesOrderProposal Proposal);
