using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ShopManagement.Api.Data;

#nullable disable

namespace ShopManagement.Api.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261111100000_FlatProductCategories")]
public partial class FlatProductCategories : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("UPDATE \"Categories\" SET \"ParentId\" = NULL WHERE \"ParentId\" IS NOT NULL;");

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Flattened category relationships cannot be reconstructed.
    }
}
