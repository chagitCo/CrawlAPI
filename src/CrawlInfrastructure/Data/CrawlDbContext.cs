namespace CrawlInfrastructure.Data;

using Microsoft.EntityFrameworkCore;
using CrawlDomain.Entities;

public sealed class CrawlDbContext : DbContext
{
    public CrawlDbContext(DbContextOptions<CrawlDbContext> options)
        : base(options)
    {
    }

    public DbSet<CrawlJob> Jobs => Set<CrawlJob>();

    public DbSet<CrawlJobStatusEntry> JobStatusEntries => Set<CrawlJobStatusEntry>();

    public DbSet<CrawledPage> Pages => Set<CrawledPage>();

    public DbSet<PageLink> Links => Set<PageLink>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CrawlJob>(entity =>
        {
            entity.ToTable("CrawlJobs");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Url).IsRequired().HasMaxLength(2048);
            entity.Property(e => e.FailureReason).HasMaxLength(2000);
            entity.Property(e => e.PendingPages).HasDefaultValue(0);
            entity.HasMany(j => j.StatusEntries)
                .WithOne()
                .HasForeignKey(e => e.JobId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasMany<CrawledPage>()
                .WithOne()
                .HasForeignKey(p => p.JobId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CrawlJobStatusEntry>(entity =>
        {
            entity.ToTable("CrawlJobStatusEntries");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(32);
            entity.HasIndex(e => new { e.JobId, e.CreatedAt });
        });

        modelBuilder.Entity<CrawledPage>(entity =>
        {
            entity.ToTable("CrawledPages");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Url).IsRequired().HasMaxLength(2048);
            entity.Property(e => e.NormalizedUrl).IsRequired().HasMaxLength(2048);
            entity.Property(e => e.Host).IsRequired().HasMaxLength(500);
            entity.Property(e => e.DomainLinkRatio).HasPrecision(18, 6);
            entity.HasIndex(e => new { e.JobId, e.NormalizedUrl }).IsUnique();
            entity.HasMany<PageLink>()
                .WithOne()
                .HasForeignKey(l => l.SourcePageId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PageLink>(entity =>
        {
            entity.ToTable("PageLinks");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.TargetUrl).IsRequired().HasMaxLength(2048);
            entity.Property(e => e.NormalizedTargetUrl).IsRequired().HasMaxLength(2048);
            entity.HasIndex(e => new { e.SourcePageId, e.NormalizedTargetUrl }).IsUnique();
        });
    }
}
