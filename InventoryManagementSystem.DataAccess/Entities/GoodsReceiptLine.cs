using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagementSystem.DataAccess.Entities;

[Table("GoodsReceiptLine")]
[Index("GoodsReceiptId", Name = "IX_GoodsReceiptLine_GoodsReceiptId")]
[Index("PurchaseOrderLineId", Name = "IX_GoodsReceiptLine_PurchaseOrderLineId")]
[Index("ProductId", Name = "IX_GoodsReceiptLine_ProductId")]
[Index("StockMovementId", Name = "UQ_GoodsReceiptLine_StockMovementId", IsUnique = true)]
public partial class GoodsReceiptLine
{
    [Key]
    public Guid Id { get; set; }

    public Guid GoodsReceiptId { get; set; }

    public Guid PurchaseOrderLineId { get; set; }

    public Guid ProductId { get; set; }

    [Column(TypeName = "decimal(18, 3)")]
    public decimal QuantityReceived { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal UnitCost { get; set; }

    public Guid StockMovementId { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; }

    [ForeignKey("GoodsReceiptId")]
    [InverseProperty("GoodsReceiptLines")]
    public virtual GoodsReceipt GoodsReceipt { get; set; } = null!;

    [ForeignKey("PurchaseOrderLineId")]
    public virtual PurchaseOrderLine PurchaseOrderLine { get; set; } = null!;

    [ForeignKey("ProductId")]
    public virtual Product Product { get; set; } = null!;

    [ForeignKey("StockMovementId")]
    public virtual StockMovement StockMovement { get; set; } = null!;
}
