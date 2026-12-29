using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Reminders.Core.Models;

namespace Reminders.Core.Database.Configurations;

public sealed class ReminderScheduleVersionConfiguration : IEntityTypeConfiguration<ReminderScheduleVersion>
{
    public void Configure(EntityTypeBuilder<ReminderScheduleVersion> builder)
    {
        builder.ToTable("reminder_schedule_versions", table =>
            table.HasCheckConstraint(
                "ck_reminder_schedule_versions_repeat_settings",
                """
                (repeat_unit IS NULL AND repeat_every IS NULL)
                OR
                (repeat_unit IS NOT NULL AND repeat_every IS NOT NULL AND repeat_every > 0)
                """));

        builder.HasOne<Reminder>()
            .WithMany()
            .HasForeignKey(version => version.ReminderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
