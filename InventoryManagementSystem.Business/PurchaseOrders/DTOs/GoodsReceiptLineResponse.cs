using System;

namespace InventoryManagementSystem.Business.PurchaseOrders.DTOs;

public class GoodsReceiptLineResponse
{
    public Guid Id { get; set; }
    public Guid PurchaseOrderLineId { get; set; }
    public int LineNumber { get; set; }
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string ProductSku { get; set; } = string.Empty;
    public decimal QuantityReceived { get; set; }
    public decimal UnitCost { get; set; }
    public Guid StockMovementId { get; set; }
    public string? Notes { get; set; }
}
