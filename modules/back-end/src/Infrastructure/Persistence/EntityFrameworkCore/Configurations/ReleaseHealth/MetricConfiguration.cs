using Domain.ReleaseHealth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.EntityFrameworkCore.Configurations.ReleaseHealth;

public class MetricConfiguration : IEntityTypeConfiguration<Metric>
{
    public void Configure(EntityTypeBuilder<Metric> builder)
    {
        builder.ToTable("release_health_metrics");
        builder.HasIndex(x => new { x.ProjectId, x.Key }).IsUnique();

        builder.Property(x => x.Key).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(256).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1024).IsRequired(false);
        builder.Property(x => x.Category).HasMaxLength(32).IsRequired(false);
        builder.Property(x => x.Versions).HasColumnType("jsonb").IsRequired();

        // Postgres xmin as an optimistic concurrency token: changes on every row update, so a racing writer makes
        // SaveChanges throw DbUpdateConcurrencyException instead of silently dropping a version. System column - no DDL,
        // Mongo unaffected.
        builder.Property(x => x.Xmin).HasColumnName("xmin").HasColumnType("xid").IsRowVersion();
    }
}
