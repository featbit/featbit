using Domain.ReleaseHealth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.EntityFrameworkCore.Configurations.ReleaseHealth;

public class SourceBindingConfiguration : IEntityTypeConfiguration<SourceBinding>
{
    public void Configure(EntityTypeBuilder<SourceBinding> builder)
    {
        builder.ToTable("release_health_source_bindings");

        // one row per revision; it also finds the current one, the highest
        builder.HasIndex(x => new { x.EnvId, x.MetricVersionId, x.Revision }).IsUnique();

        // to find what uses a metric or a metric source before deleting it
        builder.HasIndex(x => x.MetricId);
        builder.HasIndex(x => x.MetricSourceId);

        builder.Property(x => x.Query).HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.QueryStatus).HasMaxLength(32).IsRequired();
    }
}
