using Microsoft.EntityFrameworkCore;
using Reminders.Core.Models;

namespace Reminders.Worker.Tests.Infrastructure;

public class PostgresFixtureTests : IClassFixture<PostgresFixture>
{
    private readonly PostgresFixture fixture;

    public PostgresFixtureTests(PostgresFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task AppliesMigrationsAndSharesDataBetweenIndependentContexts()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var first = fixture.CreateDbContext();
        await using var second = fixture.CreateDbContext();

        Assert.NotSame(first, second);

        var expectedMigrations = first.Database.GetMigrations();
        var appliedMigrations = await second.Database.GetAppliedMigrationsAsync(cancellationToken);

        Assert.NotEmpty(expectedMigrations);
        Assert.Equal(expectedMigrations, appliedMigrations);

        var scheduledAt = new DateTime(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);
        var author = new User
        {
            Id = Guid.NewGuid(),
            Email = "postgres-fixture@example.test",
            PasswordHash = "test-hash",
            CreatedAt = scheduledAt
        };
        var team = new Team
        {
            Id = Guid.NewGuid(),
            Name = "Тестовая команда",
            CreatedAt = scheduledAt
        };
        var reminder = new Reminder
        {
            Id = Guid.NewGuid(),
            AuthorId = author.Id,
            TeamId = team.Id,
            Title = "Проверка тестовой базы",
            StartLocal = DateTime.SpecifyKind(scheduledAt, DateTimeKind.Unspecified),
            TimeZoneId = TimeZoneInfo.Utc.Id,
            NextFireAt = scheduledAt,
            CreatedAt = scheduledAt
        };

        first.AddRange(author, team, reminder);
        await first.SaveChangesAsync(cancellationToken);

        var readByFirst = await first.Reminders
            .AsNoTracking()
            .SingleAsync(item => item.Id == reminder.Id, cancellationToken);
        var readBySecond = await second.Reminders
            .AsNoTracking()
            .SingleAsync(item => item.Id == reminder.Id, cancellationToken);

        Assert.Equal(reminder.Title, readByFirst.Title);
        Assert.Equal(reminder.Title, readBySecond.Title);
        Assert.Equal(scheduledAt, readBySecond.NextFireAt);
    }
}
