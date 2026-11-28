using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopManagement.Api.Migrations
{
    /// <inheritdoc />
    public partial class OilFiltersBySakuraNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Oil filters under Product creation go by Sakura's C- number instead of the distributor's SC- number
            // (SC-1706 → "Sakura oil filter C-1706", code C-1706). FilterCatalog keeps the SC- number for price lists.
            migrationBuilder.Sql("""
                UPDATE "ProductCatalog" c
                SET "Code" = f."MakerNo", "Name" = f."Brand" || ' oil filter ' || f."MakerNo"
                FROM "FilterCatalog" f
                WHERE c."FilterCatalogItemId" = f."Id" AND f."PartNo" ILIKE 'SC-%' AND f."MakerNo" IS NOT NULL AND f."MakerNo" <> ''
                  AND lower(f."MakerNo") <> lower(f."PartNo")
                  AND NOT EXISTS (SELECT 1 FROM "ProductCatalog" x WHERE x."Id" <> c."Id" AND (x."Code" = f."MakerNo"
                      OR (x."ProductTypeId" = c."ProductTypeId" AND lower(x."Name") = lower(f."Brand" || ' oil filter ' || f."MakerNo"))));
                """);
            // A filter whose maker number is the same SC- number (SC-1310) just shows it once
            migrationBuilder.Sql("""
                UPDATE "ProductCatalog" c SET "Name" = f."Brand" || ' oil filter ' || f."PartNo"
                FROM "FilterCatalog" f
                WHERE c."FilterCatalogItemId" = f."Id" AND lower(f."MakerNo") = lower(f."PartNo")
                  AND lower(c."Name") = lower(f."Brand" || ' oil filter ' || f."PartNo" || ' (' || f."MakerNo" || ')');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "ProductCatalog" c
                SET "Code" = f."PartNo", "Name" = f."Brand" || ' oil filter ' || f."PartNo" || ' (' || f."MakerNo" || ')'
                FROM "FilterCatalog" f
                WHERE c."FilterCatalogItemId" = f."Id" AND f."PartNo" ILIKE 'SC-%' AND c."Code" = f."MakerNo";
                """);
        }
    }
}
