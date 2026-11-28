using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopManagement.Api.Migrations
{
    /// <inheritdoc />
    public partial class ProductCatalogUniversalJoints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // GMB universal joints under Product creation › Vehicle-UniversalJoints (Data/Seed/build_product_catalog_sql.py)
            migrationBuilder.Sql(SeedSql.Read("gmb-universal-joints-2026-06-04.sql"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Products registered from these keep their own data; only their link is cleared (ON DELETE SET NULL)
            migrationBuilder.Sql("""DELETE FROM "ProductCatalog" WHERE "Source" = 'GMB universal joint price list 2026-06-04';""");
            migrationBuilder.Sql("""
                DELETE FROM "ProductTypes" t WHERE t."Name" = 'Vehicle-UniversalJoints'
                  AND NOT EXISTS (SELECT 1 FROM "Products" p WHERE p."ProductTypeId" = t."Id")
                  AND NOT EXISTS (SELECT 1 FROM "ProductCatalog" c WHERE c."ProductTypeId" = t."Id");
                """);
        }
    }
}
