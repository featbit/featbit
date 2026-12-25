using Domain.ReleaseHealth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.EntityFrameworkCore.Configurations.ReleaseHealth;

public class MetricSnapshotConfiguration : IEntityTypeConfiguration<MetricSnapshot>
{
    public void Configure(EntityTypeBuilder<MetricSnapshot> builder)
    {
        builder.ToTable("release_health_metric_snapshots");
        builder.HasIndex(x => new { x.BindingId, x.QueriedAt }).IsDescending(false, true);
        builder.HasIndex(x => x.QueriedAt);

        builder.Property(x => x.Status).HasMaxLength(32).IsRequired();
        builder.Property(x => x.FailureReason).HasMaxLength(64).IsRequired(false);
        builder.Property(x => x.Points).HasColumnType("jsonb").IsRequired();
    }
}
