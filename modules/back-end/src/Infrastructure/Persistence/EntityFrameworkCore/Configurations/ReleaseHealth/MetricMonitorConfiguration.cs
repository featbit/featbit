using Domain.ReleaseHealth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.EntityFrameworkCore.Configurations.ReleaseHealth;

public class MetricMonitorConfiguration : IEntityTypeConfiguration<MetricMonitor>
{
    public void Configure(EntityTypeBuilder<MetricMonitor> builder)
    {
        builder.ToTable("release_health_metric_monitors");
        builder.HasIndex(x => new { x.EnvId, x.MetricId }).IsUnique();
    }
}
