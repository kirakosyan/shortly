using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Shortly.Api.Data;

namespace Shortly.Api.Data.Migrations;

[DbContext(typeof(ShortlyDbContext))]
[Migration("20260418_01_CreatePhase1Schema")]
public partial class _20260418_01_CreatePhase1Schema : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Domains",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Host = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                SortOrder = table.Column<int>(type: "int", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Domains", domain => domain.Id);
            });

        migrationBuilder.CreateTable(
            name: "ShortUrls",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                DomainId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OriginalUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                OriginalUrlHash = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                ShortCode = table.Column<string>(
                    type: "varchar(32)",
                    unicode: false,
                    maxLength: 32,
                    nullable: false,
                    collation: ShortlyDbContext.ShortCodeCollation),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                DeletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ShortUrls", shortUrl => shortUrl.Id);
                table.ForeignKey(
                    name: "FK_ShortUrls_Domains_DomainId",
                    column: shortUrl => shortUrl.DomainId,
                    principalTable: "Domains",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "UrlVisits",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ShortUrlId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                VisitedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                RemoteIp = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                UserAgent = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                Referrer = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UrlVisits", visit => visit.Id);
                table.ForeignKey(
                    name: "FK_UrlVisits_ShortUrls_ShortUrlId",
                    column: visit => visit.ShortUrlId,
                    principalTable: "ShortUrls",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Domains_Host",
            table: "Domains",
            column: "Host",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ShortUrls_DomainId_OriginalUrlHash_DeletedAtUtc",
            table: "ShortUrls",
            columns: new[] { "DomainId", "OriginalUrlHash", "DeletedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_ShortUrls_ShortCode",
            table: "ShortUrls",
            column: "ShortCode",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UrlVisits_ShortUrlId_VisitedAtUtc",
            table: "UrlVisits",
            columns: new[] { "ShortUrlId", "VisitedAtUtc" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "UrlVisits");

        migrationBuilder.DropTable(
            name: "ShortUrls");

        migrationBuilder.DropTable(
            name: "Domains");
    }
}
