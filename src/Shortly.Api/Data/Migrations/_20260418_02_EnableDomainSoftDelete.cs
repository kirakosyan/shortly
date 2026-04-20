using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Shortly.Api.Data;

namespace Shortly.Api.Data.Migrations;

[DbContext(typeof(ShortlyDbContext))]
[Migration("20260418_02_EnableDomainSoftDelete")]
public partial class _20260418_02_EnableDomainSoftDelete : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "DeletedAtUtc",
            table: "Domains",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.DropIndex(
            name: "IX_Domains_Host",
            table: "Domains");

        migrationBuilder.CreateIndex(
            name: "IX_Domains_Host",
            table: "Domains",
            column: "Host",
            unique: true,
            filter: "[DeletedAtUtc] IS NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Domains_Host",
            table: "Domains");

        migrationBuilder.DropColumn(
            name: "DeletedAtUtc",
            table: "Domains");

        migrationBuilder.CreateIndex(
            name: "IX_Domains_Host",
            table: "Domains",
            column: "Host",
            unique: true);
    }
}
