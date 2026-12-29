using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Reminders.Core.Models;
using Reminders.Core.Validation;

namespace Reminders.Core.Database.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users", table =>
            table.HasCheckConstraint("ck_users_email_normalized", "email = lower(btrim(email))"));

        builder.HasKey(user => user.Id);

        builder.Property(user => user.Email)
            .HasMaxLength(ValidationLimits.EmailMaxLength);

        builder.Property(user => user.FirstName)
            .HasMaxLength(ValidationLimits.FirstNameMaxLength)
            .IsConcurrencyToken();

        builder.Property(user => user.LastName)
            .HasMaxLength(ValidationLimits.LastNameMaxLength)
            .IsConcurrencyToken();

        builder.Property(user => user.PasswordHash)
            .IsConcurrencyToken();

        builder.Property(user => user.DeactivatedAt)
            .IsConcurrencyToken();

        builder.HasIndex(user => user.Email)
            .IsUnique();
    }
}
