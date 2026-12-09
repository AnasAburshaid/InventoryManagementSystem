using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryManagementSystem.DataAccess.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesOrderFulfillmentIdempotency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FulfillmentReferenceNumber",
                table: "StockMovement",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_StockMovement_SO_FulfillmentRef",
                table: "StockMovement",
                columns: new[] { "ReferenceType", "ReferenceId", "FulfillmentReferenceNumber" },
                unique: true,
                filter: "[FulfillmentReferenceNumber] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_StockMovement_SO_FulfillmentRef",
                table: "StockMovement");

            migrationBuilder.DropColumn(
                name: "FulfillmentReferenceNumber",
                table: "StockMovement");
        }
    }
}
