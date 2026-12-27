using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Reminders.Core.Models;
using Reminders.Core.Validation;

namespace Reminders.Core.Database.Configurations;

public class TeamConfiguration : IEntityTypeConfiguration<Team>
{
    public void Configure(EntityTypeBuilder<Team> builder)
    {
        builder.ToTable("teams", table =>
        {
            table.HasCheckConstraint(
                "ck_teams_invite_fields_together",
                "(invite_token_hash IS NULL) = (invite_expires_at IS NULL)");

            // У ранее выданных приглашений есть только хеш и срок действия.
            table.HasCheckConstraint(
                "ck_teams_protected_invite_requires_hash",
                "protected_invite_token IS NULL OR invite_token_hash IS NOT NULL");
        });

        builder.Property(team => team.Name)
            .HasMaxLength(ValidationLimits.TeamNameMaxLength);

        builder.Property(team => team.Color)
            .HasMaxLength(ValidationLimits.TeamColorLength);

        builder.Property(team => team.Icon)
            .HasMaxLength(ValidationLimits.TeamIconMaxLength);

        builder.HasIndex(team => team.InviteTokenHash)
            .IsUnique()
            .HasFilter("invite_token_hash IS NOT NULL");
    }
}
