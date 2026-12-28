using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Reminders.Core.Models;

namespace Reminders.Core.Database.Configurations;

public class ReminderCompletionConfiguration : IEntityTypeConfiguration<ReminderCompletion>
{
    public void Configure(EntityTypeBuilder<ReminderCompletion> builder)
    {
        builder.ToTable("reminder_completions", table =>
            table.HasCheckConstraint(
                "ck_reminder_completions_reopened_at",
                "reopened_at IS NULL OR reopened_at >= completed_at"));

        builder.HasOne<Reminder>()
            .WithMany()
            .HasForeignKey(completion => completion.ReminderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(completion => completion.CompletedById)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
