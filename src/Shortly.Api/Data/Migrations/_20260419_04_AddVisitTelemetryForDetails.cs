using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Shortly.Api.Data;

namespace Shortly.Api.Data.Migrations;

[DbContext(typeof(ShortlyDbContext))]
[Migration("20260419_04_AddVisitTelemetryForDetails")]
public partial class _20260419_04_AddVisitTelemetryForDetails : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "AcceptLanguage",
            table: "UrlVisits",
            type: "varchar(256)",
            unicode: false,
            maxLength: 256,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "BrowserName",
            table: "UrlVisits",
            type: "varchar(64)",
            unicode: false,
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "BrowserVersion",
            table: "UrlVisits",
            type: "varchar(64)",
            unicode: false,
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "DeviceType",
            table: "UrlVisits",
            type: "varchar(32)",
            unicode: false,
            maxLength: 32,
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "IsBot",
            table: "UrlVisits",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "OperatingSystem",
            table: "UrlVisits",
            type: "nvarchar(128)",
            maxLength: 128,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "AcceptLanguage",
            table: "UrlVisits");

        migrationBuilder.DropColumn(
            name: "BrowserName",
            table: "UrlVisits");

        migrationBuilder.DropColumn(
            name: "BrowserVersion",
            table: "UrlVisits");

        migrationBuilder.DropColumn(
            name: "DeviceType",
            table: "UrlVisits");

        migrationBuilder.DropColumn(
            name: "IsBot",
            table: "UrlVisits");

        migrationBuilder.DropColumn(
            name: "OperatingSystem",
            table: "UrlVisits");
    }
}
