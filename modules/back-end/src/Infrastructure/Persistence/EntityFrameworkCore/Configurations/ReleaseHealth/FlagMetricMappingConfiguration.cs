using Domain.ReleaseHealth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.EntityFrameworkCore.Configurations.ReleaseHealth;

public class FlagMetricMappingConfiguration : IEntityTypeConfiguration<FlagMetricMapping>
{
    public void Configure(EntityTypeBuilder<FlagMetricMapping> builder)
    {
        builder.ToTable("release_health_flag_metric_mappings");
        builder.HasIndex(x => new { x.EnvId, x.FlagId, x.MetricId }).IsUnique();

        builder.Property(x => x.Rules).HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.RuleResults).HasColumnType("jsonb").IsRequired();
    }
}
