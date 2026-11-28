using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopManagement.Api.Migrations
{
    /// <inheritdoc />
    public partial class ProductCatalogBrakeWashers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Brake washers under Product creation › Brake Washer (Data/Seed/build_product_catalog_sql.py)
            migrationBuilder.Sql(SeedSql.Read("brake-washers-2026-11-12.sql"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Products registered from these keep their own data; only their link is cleared (ON DELETE SET NULL)
            migrationBuilder.Sql("""DELETE FROM "ProductCatalog" WHERE "Source" = 'Brake washer list 2026-11-12 (screenshots)';""");
            migrationBuilder.Sql("""
                DELETE FROM "ProductTypes" t WHERE t."Name" = 'Brake Washer'
                  AND NOT EXISTS (SELECT 1 FROM "Products" p WHERE p."ProductTypeId" = t."Id")
                  AND NOT EXISTS (SELECT 1 FROM "ProductCatalog" c WHERE c."ProductTypeId" = t."Id");
                """);
        }
    }
}
