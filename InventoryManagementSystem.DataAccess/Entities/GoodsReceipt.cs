using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagementSystem.DataAccess.Entities;

[Table("GoodsReceipt")]
[Index("ReceiptNumber", Name = "UQ_GoodsReceipt_ReceiptNumber", IsUnique = true)]
[Index("PurchaseOrderId", Name = "IX_GoodsReceipt_PurchaseOrderId")]
[Index("WarehouseId", Name = "IX_GoodsReceipt_WarehouseId")]
[Index("ReceivedAt", Name = "IX_GoodsReceipt_ReceivedAt")]
public partial class GoodsReceipt
{
    [Key]
    public Guid Id { get; set; }

    [StringLength(30)]
    public string ReceiptNumber { get; set; } = null!;

    public Guid PurchaseOrderId { get; set; }

    public Guid WarehouseId { get; set; }

    [StringLength(100)]
    public string? ReceiptReferenceNumber { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    [StringLength(450)]
    public string ReceivedByUserId { get; set; } = null!;

    public DateTime ReceivedAt { get; set; }

    [ForeignKey("PurchaseOrderId")]
    [InverseProperty("GoodsReceipts")]
    public virtual PurchaseOrder PurchaseOrder { get; set; } = null!;

    [ForeignKey("WarehouseId")]
    public virtual Warehouse Warehouse { get; set; } = null!;

    [InverseProperty("GoodsReceipt")]
    public virtual ICollection<GoodsReceiptLine> GoodsReceiptLines { get; set; } = new List<GoodsReceiptLine>();
}
