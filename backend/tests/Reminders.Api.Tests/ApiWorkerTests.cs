using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Reminders.Api.Tests.Infrastructure;
using Reminders.Core;
using Reminders.Core.Config;
using Reminders.Core.Database;
using Reminders.Core.Dtos;
using Reminders.Core.Models;
using Reminders.Core.Services;
using Reminders.Core.Utils;
using Reminders.Worker.Jobs;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace Reminders.Api.Tests;

public sealed class ApiWorkerTests : IClassFixture<ApiFactory>
{
    private const long TelegramChatId = -1_000_000_000_001;
    private static readonly TimeSpan PollInterval = TimeSpan.FromHours(1);
    private static readonly TimeSpan JobTimeout = TimeSpan.FromSeconds(30);

    private readonly ApiFactory factory;

    public ApiWorkerTests(ApiFactory factory)
    {
        this.factory = factory;
    }

    [Fact]
    public async Task CreateReminder_WorkerDeliversItAndApiReturnsDeliveryStatus()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var (teamId, adminId, targetId) = await SeedTeamWithChatAsync(cancellationToken);
        var fireAt = factory.Clock.GetUtcNow().UtcDateTime.AddHours(1);
        var reminder = new ReminderCreateRequest
        {
            Title = "Подготовить отчёт",
            StartLocal = DateTime.SpecifyKind(fireAt, DateTimeKind.Unspecified),
            TimeZoneId = TimeZoneInfo.Utc.Id
        };
        using var client = factory.CreateAuthenticatedClient(adminId);
        using var createResponse = await client.PostAsJsonAsync(
            $"/api/teams/{teamId}/reminders", reminder, cancellationToken);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = Assert.IsType<ReminderResponse>(await createResponse.Content
            .ReadFromJsonAsync<ReminderResponse>(cancellationToken));
        var location = Assert.IsType<Uri>(createResponse.Headers.Location, exactMatch: false);

        var telegram = Substitute.For<ITelegramBotClient>();
        telegram.SendRequest(Arg.Any<SendMessageRequest>(), Arg.Any<CancellationToken>()).Returns(new Message());
        await using var workerServices = CreateWorkerServices(telegram);
        var scopeFactory = workerServices.GetRequiredService<IServiceScopeFactory>();

        factory.Clock.Advance(TimeSpan.FromHours(1));
        await RunOnePassAsync(timer => new SchedulerJob(
            PollInterval, timer, workerServices.GetRequiredService<ILogger<SchedulerJob>>(), scopeFactory),
            cancellationToken);

        await using var readScope = factory.Services.CreateAsyncScope();
        var dbContext = readScope.ServiceProvider.GetRequiredService<RemindersDbContext>();
        var pending = Assert.Single(await dbContext.Deliveries.AsNoTracking()
            .Where(delivery => delivery.ReminderId == created.ReminderId)
            .ToListAsync(cancellationToken));
        Assert.Equal(DeliveryStatus.Pending, pending.Status);
        Assert.Equal(targetId, pending.TargetId);
        Assert.Equal(fireAt, pending.ScheduledAt);

        var dispatcherOptions = workerServices.GetRequiredService<IOptions<DispatcherOptions>>().Value;
        await RunOnePassAsync(timer => new DispatcherJob(
            PollInterval, timer, workerServices.GetRequiredService<ILogger<DispatcherJob>>(),
            scopeFactory, dispatcherOptions.MaxParallelSends), cancellationToken);

        var call = Assert.Single(telegram.ReceivedCalls());
        var sent = Assert.IsType<SendMessageRequest>(call.GetArguments()[0]);
        Assert.Equal(TelegramChatId, sent.ChatId.Identifier);
        Assert.Contains(reminder.Title, sent.Text);

        using var readResponse = await client.GetAsync(location, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, readResponse.StatusCode);
        var details = await readResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var lastDelivery = details.GetProperty("lastDelivery");
        Assert.Equal(pending.Id, lastDelivery.GetProperty("deliveryId").GetGuid());
        Assert.Equal(targetId, lastDelivery.GetProperty("channelTargetId").GetGuid());
        Assert.Equal(nameof(DeliveryStatus.Delivered), lastDelivery.GetProperty("status").GetString());
        Assert.Equal(fireAt, lastDelivery.GetProperty("deliveredAt").GetDateTime());
    }

    private ServiceProvider CreateWorkerServices(ITelegramBotClient telegram)
    {
        var apiConfiguration = factory.Services.GetRequiredService<IConfiguration>();
        var configuration = new ConfigurationManager();
        configuration["databaseUrl"] = apiConfiguration["databaseUrl"];
        configuration["App:BaseUrl"] = "https://napomni.example.test";

        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(factory.Clock);
        services.AddSingleton(telegram);
        services.AddCore(configuration);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    private async Task<(Guid TeamId, Guid AdminId, Guid TargetId)> SeedTeamWithChatAsync(
        CancellationToken cancellationToken)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var authService = scope.ServiceProvider.GetRequiredService<AuthService>();
        var teamService = scope.ServiceProvider.GetRequiredService<TeamService>();
        var dbContext = scope.ServiceProvider.GetRequiredService<RemindersDbContext>();
        var admin = await authService.RegisterAsync(new RegisterRequest
        {
            Email = $"worker-test-{Guid.NewGuid():N}@example.test",
            Password = "test-password-123"
        }, cancellationToken);
        var team = await teamService.CreateAsync(admin.Id, new TeamCreateRequest
        {
            Name = "Тестовая команда Worker"
        }, cancellationToken);

        var target = new ChannelTarget
        {
            Id = Guid.NewGuid(),
            TeamId = team.TeamId,
            Type = ChannelType.Telegram,
            Address = TelegramChatId.ToString(CultureInfo.InvariantCulture),
            Title = "Тестовый чат",
            CreatedAt = factory.Clock.GetUtcNow().UtcDateTime
        };
        dbContext.ChannelTargets.Add(target);
        await dbContext.SaveChangesAsync(cancellationToken);

        return (team.TeamId, admin.Id, target.Id);
    }

    private static async Task RunOnePassAsync(
        Func<TimeProvider, BackgroundService> createJob, CancellationToken cancellationToken)
    {
        var timer = new PollTimeProvider();
        using var job = createJob(timer);
        await job.StartAsync(cancellationToken);

        try
        {
            // Задача ставит таймер только после завершения прохода. Время таймера не продвигаем.
            await timer.PollStarted.WaitAsync(JobTimeout, cancellationToken);
        }
        finally
        {
            using var stopTimeout = new CancellationTokenSource(JobTimeout);
            await job.StopAsync(stopTimeout.Token);
        }
    }

    private sealed class PollTimeProvider : FakeTimeProvider
    {
        private readonly TaskCompletionSource pollStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task PollStarted => pollStarted.Task;

        public override ITimer CreateTimer(
            TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, dueTime, period);
            if (dueTime == PollInterval)
                pollStarted.TrySetResult();

            return timer;
        }
    }
}
