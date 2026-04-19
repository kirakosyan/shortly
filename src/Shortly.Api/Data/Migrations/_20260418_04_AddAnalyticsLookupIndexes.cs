using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Shortly.Api.Data;

namespace Shortly.Api.Data.Migrations;

[DbContext(typeof(ShortlyDbContext))]
[Migration("20260418_04_AddAnalyticsLookupIndexes")]
public partial class _20260418_04_AddAnalyticsLookupIndexes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_ShortUrls_CreatedAtUtc",
            table: "ShortUrls",
            column: "CreatedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_UrlVisits_VisitedAtUtc",
            table: "UrlVisits",
            column: "VisitedAtUtc");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_ShortUrls_CreatedAtUtc",
            table: "ShortUrls");

        migrationBuilder.DropIndex(
            name: "IX_UrlVisits_VisitedAtUtc",
            table: "UrlVisits");
    }
}
