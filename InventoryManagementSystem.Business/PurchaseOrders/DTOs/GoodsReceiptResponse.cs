using System;
using System.Collections.Generic;

namespace InventoryManagementSystem.Business.PurchaseOrders.DTOs;

public class GoodsReceiptResponse
{
    public Guid Id { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public Guid PurchaseOrderId { get; set; }
    public string PurchaseOrderNumber { get; set; } = string.Empty;
    public Guid WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public string? ReceiptReferenceNumber { get; set; }
    public string? Notes { get; set; }
    public string ReceivedByUserId { get; set; } = string.Empty;
    public DateTime ReceivedAt { get; set; }
    public List<GoodsReceiptLineResponse> Lines { get; set; } = new();
}
