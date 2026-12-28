using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Reminders.Core.Models;
using Reminders.Core.Utils;

namespace Reminders.Core.Database.Configurations
{
    public class ChannelBindingConfiguration : IEntityTypeConfiguration<ChannelBinding>
    {
        public void Configure(EntityTypeBuilder<ChannelBinding> builder)
        {
            builder.ToTable("channel_bindings", table =>
            {
                table.HasCheckConstraint(
                    "ck_channel_bindings_expires_at",
                    "expires_at > created_at");

                table.HasCheckConstraint(
                    "ck_channel_bindings_used_at",
                    "used_at IS NULL OR (used_at >= created_at AND used_at < expires_at)");

                table.HasCheckConstraint(
                    "ck_channel_bindings_result",
                    "num_nonnulls(used_at, cancelled_at, failure_reason) <= 1");

                table.HasCheckConstraint(
                    "ck_channel_bindings_kind",
                    $"""
                    (kind = {(int)ChannelBindingKind.Connect} AND target_id IS NULL)
                    OR (kind IN ({(int)ChannelBindingKind.Replace}, {(int)ChannelBindingKind.Reconnect}) AND target_id IS NOT NULL)
                    """);
            });

            builder.HasOne<Team>()
                .WithMany()
                .HasForeignKey(binding => binding.TeamId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasIndex(binding => binding.CodeHash)
                .IsUnique();

            builder.Property(binding => binding.UsedAt).IsConcurrencyToken();
            builder.Property(binding => binding.CancelledAt).IsConcurrencyToken();
            builder.Property(binding => binding.FailureReason).IsConcurrencyToken();

            builder.HasOne<ChannelTarget>()
                .WithMany()
                .HasForeignKey(binding => new { binding.TeamId, binding.TargetId })
                .HasPrincipalKey(target => new { target.TeamId, target.Id })
                .OnDelete(DeleteBehavior.NoAction);
        }
    }
}
