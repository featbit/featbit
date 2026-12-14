using Domain.ReleaseHealth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.EntityFrameworkCore.Configurations.ReleaseHealth;

public class MetricSourceConfiguration : IEntityTypeConfiguration<MetricSource>
{
    public void Configure(EntityTypeBuilder<MetricSource> builder)
    {
        builder.ToTable("release_health_metric_sources");
        builder.HasIndex(x => x.EnvId);

        builder.Property(x => x.Name).HasMaxLength(256).IsRequired();
        builder.Property(x => x.ProviderType).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Settings).HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.Credential).HasColumnType("jsonb").IsRequired(false);
    }
}