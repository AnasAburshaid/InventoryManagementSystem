using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagementSystem.DataAccess.Entities;

[Table("Product")]
[Index("BrandId", Name = "IX_Product_BrandId")]
[Index("CategoryId", Name = "IX_Product_CategoryId")]
[Index("Sku", Name = "UQ_Product_SKU", IsUnique = true)]
public partial class Product
{
    [Key]
    public Guid Id { get; set; }

    [Column("SKU")]
    [StringLength(50)]
    [Unicode(false)]
    public string Sku { get; set; } = null!;

    [StringLength(200)]
    public string Name { get; set; } = null!;

    public Guid UnitOfMeasureId { get; set; }

    [ForeignKey("UnitOfMeasureId")]
    [InverseProperty("Products")]
    public virtual UnitOfMeasure UnitOfMeasure { get; set; } = null!;

    public int ReorderThreshold { get; set; }

    public Guid CategoryId { get; set; }

    public DateTime CreatedAt { get; set; }

    public bool IsActive { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal SellingPrice { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? DefaultSellingPrice { get; set; }

    public Guid? BrandId { get; set; }

    [ForeignKey("BrandId")]
    [InverseProperty("Products")]
    public virtual Brand? Brand { get; set; }

    [ForeignKey("CategoryId")]
    [InverseProperty("Products")]
    public virtual Category Category { get; set; } = null!;

    [InverseProperty("Product")]
    public virtual ICollection<SupplierProduct> SupplierProducts { get; set; } = new List<SupplierProduct>();

    [InverseProperty("Product")]
    public virtual ICollection<PurchaseOrderLine> PurchaseOrderLines { get; set; } = new List<PurchaseOrderLine>();

    [InverseProperty("Product")]
    public virtual ICollection<SalesOrderLine> SalesOrderLines { get; set; } = new List<SalesOrderLine>();

    [InverseProperty("Product")]
    public virtual ICollection<SupplierStockMovement> SupplierStockMovements { get; set; } = new List<SupplierStockMovement>();
}
