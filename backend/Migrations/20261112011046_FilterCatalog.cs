using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ShopManagement.Api.Migrations
{
    /// <inheritdoc />
    public partial class FilterCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FilterCatalogItemId",
                table: "Products",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FilterCatalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Brand = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    PartNo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    MakerNo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    CrossReference = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    MakeGroup = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Applications = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ListPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    Source = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedById = table.Column<int>(type: "integer", nullable: true),
                    UpdatedById = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FilterCatalog", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Products_FilterCatalogItemId",
                table: "Products",
                column: "FilterCatalogItemId");

            migrationBuilder.CreateIndex(
                name: "IX_FilterCatalog_Brand_Kind_PartNo_MakeGroup",
                table: "FilterCatalog",
                columns: new[] { "Brand", "Kind", "PartNo", "MakeGroup" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FilterCatalog_MakerNo",
                table: "FilterCatalog",
                column: "MakerNo");

            migrationBuilder.CreateIndex(
                name: "IX_FilterCatalog_PartNo",
                table: "FilterCatalog",
                column: "PartNo");

            migrationBuilder.AddForeignKey(
                name: "FK_Products_FilterCatalog_FilterCatalogItemId",
                table: "Products",
                column: "FilterCatalogItemId",
                principalTable: "FilterCatalog",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Products_FilterCatalog_FilterCatalogItemId",
                table: "Products");

            migrationBuilder.DropTable(
                name: "FilterCatalog");

            migrationBuilder.DropIndex(
                name: "IX_Products_FilterCatalogItemId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "FilterCatalogItemId",
                table: "Products");
        }
    }
}
