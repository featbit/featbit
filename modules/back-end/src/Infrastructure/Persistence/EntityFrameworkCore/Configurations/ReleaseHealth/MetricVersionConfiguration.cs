using Domain.ReleaseHealth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.EntityFrameworkCore.Configurations.ReleaseHealth;

public class MetricVersionConfiguration : IEntityTypeConfiguration<MetricVersion>
{
    public void Configure(EntityTypeBuilder<MetricVersion> builder)
    {
        builder.ToTable("release_health_metric_versions");
        builder.HasIndex(x => new { x.MetricId, x.Version }).IsUnique();

        builder.Property(x => x.ResultSemantics).HasMaxLength(1024).IsRequired();
        builder.Property(x => x.ResultContract).HasColumnType("jsonb").IsRequired();
    }
}
