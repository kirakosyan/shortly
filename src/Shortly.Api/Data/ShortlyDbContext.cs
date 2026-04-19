using Microsoft.EntityFrameworkCore;
using Shortly.Api.Models;

namespace Shortly.Api.Data;

public sealed class ShortlyDbContext(DbContextOptions<ShortlyDbContext> options) : DbContext(options)
{
    public const string ShortCodeCollation = "SQL_Latin1_General_CP1_CS_AS";

    public DbSet<DomainEntity> Domains => Set<DomainEntity>();

    public DbSet<ShortUrlEntity> ShortUrls => Set<ShortUrlEntity>();

    public DbSet<UrlVisitEntity> UrlVisits => Set<UrlVisitEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DomainEntity>(entity =>
        {
            entity.ToTable("Domains");
            entity.HasKey(domain => domain.Id);

            entity.Property(domain => domain.Host)
                .HasMaxLength(256)
                .IsRequired();

            entity.Property(domain => domain.CreatedAtUtc)
                .IsRequired();

            entity.Property(domain => domain.DeletedAtUtc);

            entity.HasIndex(domain => domain.Host)
                .IsUnique()
                .HasFilter("[DeletedAtUtc] IS NULL");
        });

        modelBuilder.Entity<ShortUrlEntity>(entity =>
        {
            entity.ToTable("ShortUrls");
            entity.HasKey(shortUrl => shortUrl.Id);

            entity.Property(shortUrl => shortUrl.OriginalUrl)
                .HasMaxLength(2048)
                .IsRequired();

            entity.Property(shortUrl => shortUrl.OriginalUrlHash)
                .HasMaxLength(64)
                .IsUnicode(false)
                .IsRequired();

            entity.Property(shortUrl => shortUrl.ShortCode)
                .HasMaxLength(32)
                .IsUnicode(false)
                .UseCollation(ShortCodeCollation)
                .IsRequired();

            entity.Property(shortUrl => shortUrl.CreatedByObjectId)
                .HasMaxLength(128)
                .IsUnicode(false);

            entity.Property(shortUrl => shortUrl.CreatedByDisplayName)
                .HasMaxLength(256);

            entity.Property(shortUrl => shortUrl.CreatedByEmail)
                .HasMaxLength(256)
                .IsUnicode(false);

            entity.Property(shortUrl => shortUrl.CreatedAtUtc)
                .IsRequired();

            entity.HasOne(shortUrl => shortUrl.Domain)
                .WithMany(domain => domain.ShortUrls)
                .HasForeignKey(shortUrl => shortUrl.DomainId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(shortUrl => shortUrl.ShortCode)
                .IsUnique();

            entity.HasIndex(shortUrl => shortUrl.CreatedAtUtc);

            entity.HasIndex(shortUrl => shortUrl.CreatedByObjectId);

            entity.HasIndex(shortUrl => new
            {
                shortUrl.DomainId,
                shortUrl.OriginalUrlHash,
                shortUrl.DeletedAtUtc
            });
        });

        modelBuilder.Entity<UrlVisitEntity>(entity =>
        {
            entity.ToTable("UrlVisits");
            entity.HasKey(visit => visit.Id);

            entity.Property(visit => visit.VisitedAtUtc)
                .IsRequired();

            entity.Property(visit => visit.RemoteIp)
                .HasMaxLength(64)
                .IsUnicode(false);

            entity.Property(visit => visit.UserAgent)
                .HasMaxLength(512);

            entity.Property(visit => visit.Referrer)
                .HasMaxLength(2048);

            entity.Property(visit => visit.AcceptLanguage)
                .HasMaxLength(256)
                .IsUnicode(false);

            entity.Property(visit => visit.DeviceType)
                .HasMaxLength(32)
                .IsUnicode(false);

            entity.Property(visit => visit.BrowserName)
                .HasMaxLength(64)
                .IsUnicode(false);

            entity.Property(visit => visit.BrowserVersion)
                .HasMaxLength(64)
                .IsUnicode(false);

            entity.Property(visit => visit.OperatingSystem)
                .HasMaxLength(128);

            entity.Property(visit => visit.IsBot)
                .IsRequired();

            entity.HasOne(visit => visit.ShortUrl)
                .WithMany(shortUrl => shortUrl.Visits)
                .HasForeignKey(visit => visit.ShortUrlId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(visit => new
            {
                visit.ShortUrlId,
                visit.VisitedAtUtc
            });

            entity.HasIndex(visit => visit.VisitedAtUtc);
        });
    }
}
