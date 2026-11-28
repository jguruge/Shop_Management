using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ShopManagement.Api.Migrations
{
    /// <inheritdoc />
    public partial class DocumentCategories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DocumentCategoryId",
                table: "Documents",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DocumentCategories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedById = table.Column<int>(type: "integer", nullable: true),
                    UpdatedById = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentCategories", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Documents_DocumentCategoryId",
                table: "Documents",
                column: "DocumentCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentCategories_Name",
                table: "DocumentCategories",
                column: "Name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Documents_DocumentCategories_DocumentCategoryId",
                table: "Documents",
                column: "DocumentCategoryId",
                principalTable: "DocumentCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // Starting categories; the shop can rename them or add its own. Documents added before categories existed go to "Other".
            migrationBuilder.Sql("""
                INSERT INTO "DocumentCategories" ("Name", "DisplayOrder", "CreatedAt")
                SELECT v.name, v.ord, now() FROM (VALUES
                  ('Business & licences', 10), ('Agreements', 20), ('Supplier documents', 30), ('Price lists', 40),
                  ('Warranty cards', 50), ('Bills & receipts', 60), ('Vehicle documents', 70), ('Photos', 80), ('Other', 90)
                ) AS v(name, ord)
                WHERE NOT EXISTS (SELECT 1 FROM "DocumentCategories" c WHERE lower(c."Name") = lower(v.name));
                UPDATE "Documents" SET "DocumentCategoryId" = (SELECT "Id" FROM "DocumentCategories" WHERE "Name" = 'Other')
                WHERE "DocumentCategoryId" IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Documents_DocumentCategories_DocumentCategoryId",
                table: "Documents");

            migrationBuilder.DropTable(
                name: "DocumentCategories");

            migrationBuilder.DropIndex(
                name: "IX_Documents_DocumentCategoryId",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "DocumentCategoryId",
                table: "Documents");
        }
    }
}
