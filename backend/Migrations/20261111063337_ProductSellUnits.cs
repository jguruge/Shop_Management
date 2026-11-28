using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ShopManagement.Api.Migrations
{
    /// <inheritdoc />
    public partial class ProductSellUnits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SellUnitId",
                table: "SaleItems",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitFactor",
                table: "SaleItems",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<string>(
                name: "UnitLabel",
                table: "SaleItems",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ProductSellUnits",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProductId = table.Column<int>(type: "integer", nullable: false),
                    Label = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Factor = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    SellingPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    MinSellingPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductSellUnits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProductSellUnits_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SaleItems_SellUnitId",
                table: "SaleItems",
                column: "SellUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductSellUnits_ProductId_Label",
                table: "ProductSellUnits",
                columns: new[] { "ProductId", "Label" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_SaleItems_ProductSellUnits_SellUnitId",
                table: "SaleItems",
                column: "SellUnitId",
                principalTable: "ProductSellUnits",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SaleItems_ProductSellUnits_SellUnitId",
                table: "SaleItems");

            migrationBuilder.DropTable(
                name: "ProductSellUnits");

            migrationBuilder.DropIndex(
                name: "IX_SaleItems_SellUnitId",
                table: "SaleItems");

            migrationBuilder.DropColumn(
                name: "SellUnitId",
                table: "SaleItems");

            migrationBuilder.DropColumn(
                name: "UnitFactor",
                table: "SaleItems");

            migrationBuilder.DropColumn(
                name: "UnitLabel",
                table: "SaleItems");
        }
    }
}
