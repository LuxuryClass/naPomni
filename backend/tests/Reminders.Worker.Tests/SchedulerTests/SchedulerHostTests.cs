using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Reminders.Core;
using Reminders.Core.Config;
using Reminders.Core.Models;
using Reminders.Core.Utils;
using Reminders.Worker.Jobs;
using Reminders.Worker.Tests.Infrastructure;

namespace Reminders.Worker.Tests.SchedulerTests;

public class SchedulerHostTests : IClassFixture<PostgresFixture>
{
    private readonly PostgresFixture fixture;

    public SchedulerHostTests(PostgresFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task StartingSchedulerHostSchedulesOnlyTheConfiguredBatch()
    {
        var testCancellationToken = TestContext.Current.CancellationToken;
        var now = DateTime.UtcNow;
        var earlierFireAt = now.Date.AddHours(now.Hour - 2);
        var laterFireAt = earlierFireAt.AddHours(1);
        var (earlierId, laterId, activeTargetId) = await SeedRemindersAsync(
            earlierFireAt, laterFireAt, testCancellationToken
        );

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(testCancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var cancellationToken = timeout.Token;

        using var host = CreateSchedulerHost();
        await host.StartAsync(cancellationToken);

        try
        {
            await using var dbContext = fixture.CreateDbContext();
            while (!await dbContext.Deliveries.AnyAsync(
                delivery => delivery.ReminderId == earlierId, cancellationToken))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);
            }

            var reminders = await dbContext.Reminders.AsNoTracking()
                .ToDictionaryAsync(reminder => reminder.Id, cancellationToken);
            var deliveries = await dbContext.Deliveries.AsNoTracking().ToListAsync(cancellationToken);

            Assert.Equal(1, reminders[earlierId].NextOccurrenceNumber);
            Assert.Equal(earlierFireAt.AddDays(1), reminders[earlierId].NextFireAt);
            Assert.Equal(0, reminders[laterId].NextOccurrenceNumber);
            Assert.Equal(laterFireAt, reminders[laterId].NextFireAt);

            var delivery = Assert.Single(deliveries);
            Assert.Equal(activeTargetId, delivery.TargetId);
            Assert.Equal(earlierId, delivery.ReminderId);
            Assert.Equal(earlierFireAt, delivery.ScheduledAt);
            Assert.Equal(DeliveryStatus.Pending, delivery.Status);
        }
        finally
        {
            using var stopTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await host.StopAsync(stopTimeout.Token);
        }
    }

    private IHost CreateSchedulerHost()
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            DisableDefaults = true
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["databaseUrl"] = fixture.ConnectionString,
            ["Scheduler:BatchSize"] = "1",
            ["Scheduler:PollInterval"] = "01:00:00"
        });

        builder.Services.AddCore(builder.Configuration);
        builder.Services.AddHostedService<SchedulerJob>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<SchedulerOptions>>().Value;

            return new SchedulerJob(
                options.PollInterval,
                provider.GetRequiredService<TimeProvider>(),
                provider.GetRequiredService<ILogger<SchedulerJob>>(),
                provider.GetRequiredService<IServiceScopeFactory>()
            );
        });

        return builder.Build();
    }

    private async Task<(Guid EarlierId, Guid LaterId, Guid ActiveTargetId)> SeedRemindersAsync(
        DateTime earlierFireAt,
        DateTime laterFireAt,
        CancellationToken cancellationToken)
    {
        await using var dbContext = fixture.CreateDbContext();
        var createdAt = earlierFireAt.AddDays(-1);

        var author = new User
        {
            Id = Guid.NewGuid(),
            Email = "scheduler-host@example.test",
            PasswordHash = "test-hash",
            CreatedAt = createdAt
        };
        var team = new Team
        {
            Id = Guid.NewGuid(),
            Name = "Команда для проверки запуска Worker",
            CreatedAt = createdAt
        };
        var replacedAt = earlierFireAt.AddHours(-1);
        var detachedTarget = new ChannelTarget
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            Type = ChannelType.Telegram,
            Address = "-201",
            Title = "Отвязанный чат",
            CreatedAt = createdAt,
            DetachedAt = replacedAt
        };
        var activeTarget = new ChannelTarget
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            Type = ChannelType.Telegram,
            Address = "-202",
            Title = "Активный чат",
            CreatedAt = replacedAt
        };

        Reminder CreateReminder(string title, DateTime scheduledAt)
        {
            return new Reminder
            {
                Id = Guid.NewGuid(),
                AuthorId = author.Id,
                TeamId = team.Id,
                Title = title,
                StartLocal = DateTime.SpecifyKind(scheduledAt, DateTimeKind.Unspecified),
                TimeZoneId = TimeZoneInfo.Utc.Id,
                RepeatUnit = RepeatUnit.Day,
                RepeatEvery = 1,
                NextFireAt = scheduledAt,
                CreatedAt = createdAt
            };
        }

        var earlier = CreateReminder("Первое напоминание", earlierFireAt);
        var later = CreateReminder("Второе напоминание", laterFireAt);

        dbContext.AddRange(author, team, earlier, later, detachedTarget, activeTarget);
        await dbContext.SaveChangesAsync(cancellationToken);

        return (earlier.Id, later.Id, activeTarget.Id);
    }
}
