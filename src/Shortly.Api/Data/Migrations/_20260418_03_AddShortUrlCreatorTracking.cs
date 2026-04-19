using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Shortly.Api.Data;

namespace Shortly.Api.Data.Migrations;

[DbContext(typeof(ShortlyDbContext))]
[Migration("20260418_03_AddShortUrlCreatorTracking")]
public partial class _20260418_03_AddShortUrlCreatorTracking : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CreatedByDisplayName",
            table: "ShortUrls",
            type: "nvarchar(256)",
            maxLength: 256,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "CreatedByEmail",
            table: "ShortUrls",
            type: "varchar(256)",
            unicode: false,
            maxLength: 256,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "CreatedByObjectId",
            table: "ShortUrls",
            type: "varchar(128)",
            unicode: false,
            maxLength: 128,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_ShortUrls_CreatedByObjectId",
            table: "ShortUrls",
            column: "CreatedByObjectId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_ShortUrls_CreatedByObjectId",
            table: "ShortUrls");

        migrationBuilder.DropColumn(
            name: "CreatedByDisplayName",
            table: "ShortUrls");

        migrationBuilder.DropColumn(
            name: "CreatedByEmail",
            table: "ShortUrls");

        migrationBuilder.DropColumn(
            name: "CreatedByObjectId",
            table: "ShortUrls");
    }
}
