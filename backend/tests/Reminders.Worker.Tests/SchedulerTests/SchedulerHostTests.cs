using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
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
    public async Task StartingWorkerSchedulesOnlyTheConfiguredBatch()
    {
        var testCancellationToken = TestContext.Current.CancellationToken;
        var now = DateTime.UtcNow;
        var earlierFireAt = now.Date.AddHours(now.Hour - 2);
        var laterFireAt = earlierFireAt.AddHours(1);
        var (earlierId, laterId, targetIds) = await SeedRemindersAsync(
            earlierFireAt, laterFireAt, testCancellationToken
        );

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(testCancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var cancellationToken = timeout.Token;

        using var worker = StartWorker();
        var output = worker.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var errors = worker.StandardError.ReadToEndAsync(CancellationToken.None);

        try
        {
            await using var dbContext = fixture.CreateDbContext();

            while (!await dbContext.Deliveries.AnyAsync(
                delivery => delivery.ReminderId == earlierId, cancellationToken))
            {
                if (worker.HasExited)
                    throw new InvalidOperationException(
                        $"Worker завершился до планирования с кодом {worker.ExitCode}."
                    );

                await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);
            }

            var reminders = await dbContext.Reminders.AsNoTracking()
                .ToDictionaryAsync(reminder => reminder.Id, cancellationToken);
            var deliveries = await dbContext.Deliveries.AsNoTracking().ToListAsync(cancellationToken);

            Assert.Equal(1, reminders[earlierId].NextOccurrenceNumber);
            Assert.Equal(earlierFireAt.AddDays(1), reminders[earlierId].NextFireAt);
            Assert.Equal(0, reminders[laterId].NextOccurrenceNumber);
            Assert.Equal(laterFireAt, reminders[laterId].NextFireAt);
            Assert.Equal(targetIds.Order(), deliveries.Select(delivery => delivery.TargetId).Order());

            Assert.All(deliveries, delivery =>
            {
                Assert.Equal(earlierId, delivery.ReminderId);
                Assert.Equal(earlierFireAt, delivery.ScheduledAt);
                Assert.Equal(DeliveryStatus.Pending, delivery.Status);
            });
        }
        finally
        {
            try
            {
                if (!worker.HasExited)
                    worker.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException) when (worker.HasExited)
            {
                // Процесс успел завершиться между проверкой и остановкой
            }

            await worker.WaitForExitAsync(CancellationToken.None)
                .WaitAsync(TimeSpan.FromSeconds(10), CancellationToken.None);

            var logs = await Task.WhenAll(output, errors)
                .WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);

            foreach (var log in logs)
            {
                if (!string.IsNullOrWhiteSpace(log))
                    TestContext.Current.TestOutputHelper?.WriteLine(log);
            }
        }
    }

    private Process StartWorker()
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet",
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        startInfo.ArgumentList.Add(typeof(SchedulerJob).Assembly.Location);
        startInfo.Environment["databaseUrl"] = fixture.ConnectionString;
        startInfo.Environment["Scheduler__BatchSize"] = "1";
        startInfo.Environment["Scheduler__PollInterval"] = "01:00:00";

        return Process.Start(startInfo)
            ?? throw new InvalidOperationException("Не удалось запустить Worker.");
    }

    private async Task<(Guid EarlierId, Guid LaterId, Guid[] TargetIds)> SeedRemindersAsync(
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
        var targets = new[] { "-201", "-202" }
            .Select(address => new ChannelTarget
            {
                Id = Guid.NewGuid(),
                TeamId = team.Id,
                Type = ChannelType.Telegram,
                Address = address,
                Title = $"Тестовый чат {address}",
                CreatedAt = createdAt
            })
            .ToArray();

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

        dbContext.AddRange(author, team, earlier, later);
        dbContext.ChannelTargets.AddRange(targets);
        await dbContext.SaveChangesAsync(cancellationToken);

        return (earlier.Id, later.Id, targets.Select(target => target.Id).ToArray());
    }
}
