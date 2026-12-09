using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryManagementSystem.DataAccess.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGoodsReceiptAndCostSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "UnitCost",
                table: "StockMovement",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProductNameSnapshot",
                table: "PurchaseOrderLine",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProductSkuSnapshot",
                table: "PurchaseOrderLine",
                type: "varchar(50)",
                unicode: false,
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GoodsReceipt",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "(newid())"),
                    ReceiptNumber = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    PurchaseOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptReferenceNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ReceivedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ReceivedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "(sysutcdatetime())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GoodsReceipt", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GoodsReceipt_PurchaseOrder",
                        column: x => x.PurchaseOrderId,
                        principalTable: "PurchaseOrder",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GoodsReceipt_Warehouse",
                        column: x => x.WarehouseId,
                        principalTable: "Warehouse",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GoodsReceiptLine",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "(newid())"),
                    GoodsReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PurchaseOrderLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuantityReceived = table.Column<decimal>(type: "decimal(18,3)", nullable: false),
                    UnitCost = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    StockMovementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "(sysutcdatetime())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GoodsReceiptLine", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GoodsReceiptLine_GoodsReceipt",
                        column: x => x.GoodsReceiptId,
                        principalTable: "GoodsReceipt",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GoodsReceiptLine_Product",
                        column: x => x.ProductId,
                        principalTable: "Product",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GoodsReceiptLine_PurchaseOrderLine",
                        column: x => x.PurchaseOrderLineId,
                        principalTable: "PurchaseOrderLine",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GoodsReceiptLine_StockMovement",
                        column: x => x.StockMovementId,
                        principalTable: "StockMovement",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipt_PurchaseOrderId",
                table: "GoodsReceipt",
                column: "PurchaseOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipt_ReceivedAt",
                table: "GoodsReceipt",
                column: "ReceivedAt");

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipt_WarehouseId",
                table: "GoodsReceipt",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "UQ_GoodsReceipt_ReceiptNumber",
                table: "GoodsReceipt",
                column: "ReceiptNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_GoodsReceipt_PO_Reference",
                table: "GoodsReceipt",
                columns: new[] { "PurchaseOrderId", "ReceiptReferenceNumber" },
                unique: true,
                filter: "[ReceiptReferenceNumber] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptLine_GoodsReceiptId",
                table: "GoodsReceiptLine",
                column: "GoodsReceiptId");

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptLine_ProductId",
                table: "GoodsReceiptLine",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptLine_PurchaseOrderLineId",
                table: "GoodsReceiptLine",
                column: "PurchaseOrderLineId");

            migrationBuilder.CreateIndex(
                name: "UQ_GoodsReceiptLine_StockMovementId",
                table: "GoodsReceiptLine",
                column: "StockMovementId",
                unique: true);

            migrationBuilder.Sql(@"
                UPDATE pol
                SET
                    pol.ProductNameSnapshot = COALESCE(pol.ProductNameSnapshot, p.Name),
                    pol.ProductSkuSnapshot  = COALESCE(pol.ProductSkuSnapshot, p.SKU)
                FROM [PurchaseOrderLine] pol
                INNER JOIN [Product] p ON pol.ProductId = p.Id
                WHERE pol.ProductNameSnapshot IS NULL OR pol.ProductSkuSnapshot IS NULL;

                ;WITH UnambiguousPoCosts AS (
                    SELECT PurchaseOrderId, ProductId, MIN(UnitCost) AS UnitCost
                    FROM [PurchaseOrderLine]
                    GROUP BY PurchaseOrderId, ProductId
                    HAVING COUNT(DISTINCT UnitCost) = 1
                )
                UPDATE sm
                SET sm.UnitCost = c.UnitCost
                FROM [StockMovement] sm
                INNER JOIN UnambiguousPoCosts c
                    ON sm.ReferenceId = CAST(c.PurchaseOrderId AS nvarchar(100))
                    AND sm.ProductId = c.ProductId
                WHERE sm.UnitCost IS NULL
                  AND sm.ReferenceType = 'PurchaseOrder'
                  AND sm.MovementType = 'Purchase';
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GoodsReceiptLine");

            migrationBuilder.DropTable(
                name: "GoodsReceipt");

            migrationBuilder.DropColumn(
                name: "UnitCost",
                table: "StockMovement");

            migrationBuilder.DropColumn(
                name: "ProductNameSnapshot",
                table: "PurchaseOrderLine");

            migrationBuilder.DropColumn(
                name: "ProductSkuSnapshot",
                table: "PurchaseOrderLine");
        }
    }
}
