using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InventoryManagementSystem.DataAccess.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProductDefaultSellingPrice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "DefaultSellingPrice",
                table: "Product",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.Sql(@"
                UPDATE [Product]
                SET [DefaultSellingPrice] = [SellingPrice]
                WHERE [DefaultSellingPrice] IS NULL
                  AND [SellingPrice] > 0;
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DefaultSellingPrice",
                table: "Product");
        }
    }
}
