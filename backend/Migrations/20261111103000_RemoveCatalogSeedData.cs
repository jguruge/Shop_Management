using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ShopManagement.Api.Data;

#nullable disable

namespace ShopManagement.Api.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261111103000_RemoveCatalogSeedData")]
public partial class RemoveCatalogSeedData : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DELETE FROM \"ProductTypes\" WHERE \"Name\" IN ('Engine Oil', 'Gear Oil', 'ATF / Coolant / Brake Fluid', 'Grease', 'Oil Filter', 'Brake Pad', 'Battery', 'Spark Plug');");
        migrationBuilder.Sql("DELETE FROM \"Categories\" WHERE \"Name\" IN ('Lubricants (Caltex)', 'Engine Oil', 'Petrol Engine Oil', 'Diesel Engine Oil', 'Motorcycle Oil (4T / 2T)', 'Gear Oil', 'Automatic Transmission Fluid (ATF)', 'Grease', 'Coolant', 'Brake Fluid', 'Spare Parts', 'Engine Parts', 'Filters (Oil / Air / Fuel / Cabin)', 'Brake System', 'Suspension & Steering', 'Electrical (Batteries, Bulbs, Plugs)', 'Clutch & Transmission', 'Belts & Hoses', 'Body Parts', 'Accessories');");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Seed catalog records are intentionally not restored.
    }
}
