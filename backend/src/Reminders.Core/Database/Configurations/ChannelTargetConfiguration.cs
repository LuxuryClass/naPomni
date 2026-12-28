using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Reminders.Core.Models;
using Reminders.Core.Utils;

namespace Reminders.Core.Database.Configurations;

public class ChannelTargetConfiguration : IEntityTypeConfiguration<ChannelTarget>
{
    public void Configure(EntityTypeBuilder<ChannelTarget> builder)
    {
        builder.HasOne(target => target.Team)
            .WithMany()
            .HasForeignKey(target => target.TeamId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(target => new { target.Type, target.Address })
            .HasFilter("detached_at IS NULL")
            .IsUnique();

        builder.HasIndex(target => new { target.TeamId, target.Type })
            .HasFilter($"detached_at IS NULL AND type = {(int)ChannelType.Telegram}")
            .IsUnique();
    }
}
