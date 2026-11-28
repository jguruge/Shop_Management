using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopManagement.Api.Migrations
{
    /// <inheritdoc />
    public partial class ProductCatalogData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ProductCatalogItemId",
                table: "Products",
                type: "integer",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Applications",
                table: "ProductCatalog",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500,
                oldNullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FilterCatalogItemId",
                table: "ProductCatalog",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Products_ProductCatalogItemId",
                table: "Products",
                column: "ProductCatalogItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductCatalog_FilterCatalogItemId",
                table: "ProductCatalog",
                column: "FilterCatalogItemId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProductCatalog_FilterCatalog_FilterCatalogItemId",
                table: "ProductCatalog",
                column: "FilterCatalogItemId",
                principalTable: "FilterCatalog",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_ProductCatalog_ProductCatalogItemId",
                table: "Products",
                column: "ProductCatalogItemId",
                principalTable: "ProductCatalog",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // Product creation data: Chevron lubricants, NSK bearings and the Sakura oil filters (Data/Seed/build_product_catalog_sql.py)
            migrationBuilder.Sql(SeedSql.Read("product-catalog-2026-11-12.sql"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProductCatalog_FilterCatalog_FilterCatalogItemId",
                table: "ProductCatalog");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_ProductCatalog_ProductCatalogItemId",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_ProductCatalogItemId",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_ProductCatalog_FilterCatalogItemId",
                table: "ProductCatalog");

            migrationBuilder.DropColumn(
                name: "ProductCatalogItemId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "FilterCatalogItemId",
                table: "ProductCatalog");

            migrationBuilder.AlterColumn<string>(
                name: "Applications",
                table: "ProductCatalog",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000,
                oldNullable: true);
        }
    }
}
