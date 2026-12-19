using Domain.ReleaseHealth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.EntityFrameworkCore.Configurations.ReleaseHealth;

public class MetricSourceBindingConfiguration : IEntityTypeConfiguration<MetricSourceBinding>
{
    public void Configure(EntityTypeBuilder<MetricSourceBinding> builder)
    {
        builder.ToTable("release_health_metric_source_bindings");
        builder.HasIndex(x => new { x.EnvId, x.MetricVersionId, x.Revision })
            .HasDatabaseName("ix_release_health_metric_source_bindings_revision")
            .IsUnique()
            .IsDescending(false, false, true);
        builder.HasIndex(x => new { x.EnvId, x.MetricId, x.CreatedAt, x.Id })
            .HasDatabaseName("ix_release_health_metric_source_bindings_history")
            .IsDescending(false, false, true, false);

        builder.Property(x => x.QueryConfiguration).HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.QueryStatus).HasMaxLength(32).IsRequired();
    }
}
