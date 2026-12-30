using Domain.ReleaseHealth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.EntityFrameworkCore.Configurations.ReleaseHealth;

public class AlertConfiguration : IEntityTypeConfiguration<Alert>
{
    public void Configure(EntityTypeBuilder<Alert> builder)
    {
        builder.ToTable("release_health_alerts");
        builder.HasIndex(x => x.RuleId).IsUnique().HasFilter("recovered_at IS NULL");
        builder.HasIndex(x => new { x.EnvId, x.FlagId, x.TriggeredAt }).IsDescending(false, false, true);

        builder.Property(x => x.Trigger).HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.Recovery).HasColumnType("jsonb").IsRequired(false);
    }
}
