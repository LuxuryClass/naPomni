using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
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
using Telegram.Bot.Types.Enums;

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
        var (teamId, adminId, targetId) = await SeedTeamWithChatAsync(TelegramChatId, cancellationToken);
        var fireAt = factory.Clock.GetUtcNow().UtcDateTime.AddHours(1);
        var reminder = new ReminderCreateRequest
        {
            Title = "Подготовить отчёт",
            StartLocal = DateTime.SpecifyKind(fireAt, DateTimeKind.Unspecified),
            TimeZoneId = TimeZoneInfo.Utc.Id
        };
        using var client = await factory.CreateAuthenticatedClientAsync(adminId, cancellationToken);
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

    [Fact]
    public async Task CreateBinding_TelegramReceiverConnectsChatAndApiReturnsIt()
    {
        const long chatId = -1_000_000_000_002;
        const int updateId = 100;
        const string chatTitle = "Команда в Telegram";
        var cancellationToken = TestContext.Current.CancellationToken;
        var (teamId, adminId) = await CreateTeamAsync(cancellationToken);
        using var client = await factory.CreateAuthenticatedClientAsync(adminId, cancellationToken);
        var channelsPath = $"/api/teams/{teamId}/channels";

        using var createResponse = await client.PostAsync(
            $"{channelsPath}/bindings", content: null, cancellationToken);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var bindingId = created.GetProperty("bindingId").GetGuid();
        var link = new Uri(Assert.IsType<string>(created.GetProperty("link").GetString()), UriKind.Absolute);
        Assert.Equal("t.me", link.Host);
        var code = Assert.Single(QueryHelpers.ParseQuery(link.Query)["startgroup"]);
        Assert.False(string.IsNullOrWhiteSpace(code));
        var botUsername = link.AbsolutePath.Trim('/');
        Assert.False(string.IsNullOrWhiteSpace(botUsername));
        var location = Assert.IsType<Uri>(createResponse.Headers.Location, exactMatch: false);

        var update = new Update
        {
            Id = updateId,
            Message = new Message
            {
                Id = 42,
                Text = $"/start@{botUsername} {code}",
                Chat = new Chat { Id = chatId, Type = ChatType.Supergroup, Title = chatTitle }
            }
        };
        var telegram = factory.Services.GetRequiredService<ITelegramBotClient>();
        telegram.SendRequest(Arg.Any<GetUpdatesRequest>(), Arg.Any<CancellationToken>()).Returns(new[] { update });
        await using var workerServices = CreateWorkerServices(telegram);

        await RunOnePassAsync(timer => new TelegramReceiverJob(
            PollInterval, timer, workerServices.GetRequiredService<ILogger<TelegramReceiverJob>>(),
            workerServices.GetRequiredService<IServiceScopeFactory>()), cancellationToken);

        await telegram.Received(1).SendRequest(Arg.Any<GetUpdatesRequest>(), Arg.Any<CancellationToken>());
        using var statusResponse = await client.GetAsync(location, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);
        var status = await statusResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Equal(bindingId, status.GetProperty("bindingId").GetGuid());
        Assert.Equal(nameof(ChannelBindingStatus.Completed), status.GetProperty("status").GetString());

        using var listResponse = await client.GetAsync(channelsPath, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var channels = await listResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var channel = Assert.Single(channels.EnumerateArray());
        Assert.Equal(nameof(ChannelType.Telegram), channel.GetProperty("type").GetString());
        Assert.Equal(chatTitle, channel.GetProperty("title").GetString());
        Assert.Equal("https://t.me/c/2/42", channel.GetProperty("chatLink").GetString());

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<RemindersDbContext>();
        var targetId = channel.GetProperty("channelTargetId").GetGuid();
        var target = await dbContext.ChannelTargets.AsNoTracking().SingleAsync(
            target => target.Id == targetId && target.TeamId == teamId, cancellationToken);
        Assert.Equal(chatId.ToString(CultureInfo.InvariantCulture), target.Address);
        var savedState = await dbContext.TelegramBotStates.AsNoTracking().SingleAsync(cancellationToken);
        Assert.Equal(updateId + 1L, savedState.UpdatesOffset);
    }

    [Fact]
    public async Task RetryDelivery_WorkerRedeliversItAndApiReturnsDeliveredStatus()
    {
        const long chatId = -1_000_000_000_003;
        var cancellationToken = TestContext.Current.CancellationToken;
        var (teamId, adminId, targetId) = await SeedTeamWithChatAsync(chatId, cancellationToken);
        var delay = TimeSpan.FromHours(1);
        var fireAt = factory.Clock.GetUtcNow().UtcDateTime.Add(delay);
        var reminder = new ReminderCreateRequest
        {
            Title = "Отправить отчёт повторно",
            StartLocal = DateTime.SpecifyKind(fireAt, DateTimeKind.Unspecified),
            TimeZoneId = TimeZoneInfo.Utc.Id
        };
        using var client = await factory.CreateAuthenticatedClientAsync(adminId, cancellationToken);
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
        factory.Clock.Advance(delay);
        await RunOnePassAsync(timer => new SchedulerJob(
            PollInterval, timer, workerServices.GetRequiredService<ILogger<SchedulerJob>>(), scopeFactory),
            cancellationToken);

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<RemindersDbContext>();
        var delivery = await dbContext.Deliveries.SingleAsync(
            item => item.ReminderId == created.ReminderId, cancellationToken);
        Assert.Equal(targetId, delivery.TargetId);
        Assert.Equal(DeliveryStatus.Pending, delivery.Status);

        // Готовим результат предыдущей неудачной попытки отправки.
        delivery.Status = DeliveryStatus.Failed;
        delivery.Attempts = 1;
        delivery.LastError = "Тестовая ошибка доставки";
        delivery.NextAttemptAt = fireAt.AddHours(1);
        await dbContext.SaveChangesAsync(cancellationToken);

        using var retryResponse = await client.PostAsync(
            $"/api/teams/{teamId}/deliveries/{delivery.Id}/retry", content: null, cancellationToken);
        Assert.Equal(HttpStatusCode.Accepted, retryResponse.StatusCode);
        var pending = await dbContext.Deliveries.AsNoTracking().SingleAsync(
            item => item.Id == delivery.Id, cancellationToken);
        Assert.Equal(DeliveryStatus.Pending, pending.Status);
        Assert.Equal(fireAt, pending.NextAttemptAt);

        var dispatcherOptions = workerServices.GetRequiredService<IOptions<DispatcherOptions>>().Value;
        await RunOnePassAsync(timer => new DispatcherJob(
            PollInterval, timer, workerServices.GetRequiredService<ILogger<DispatcherJob>>(),
            scopeFactory, dispatcherOptions.MaxParallelSends), cancellationToken);

        var call = Assert.Single(telegram.ReceivedCalls());
        var sent = Assert.IsType<SendMessageRequest>(call.GetArguments()[0]);
        Assert.Equal(chatId, sent.ChatId.Identifier);
        Assert.Contains(reminder.Title, sent.Text);

        using var readResponse = await client.GetAsync(location, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, readResponse.StatusCode);
        var details = await readResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var lastDelivery = details.GetProperty("lastDelivery");
        Assert.Equal(delivery.Id, lastDelivery.GetProperty("deliveryId").GetGuid());
        Assert.Equal(nameof(DeliveryStatus.Delivered), lastDelivery.GetProperty("status").GetString());
        Assert.Equal(fireAt, lastDelivery.GetProperty("deliveredAt").GetDateTime());

        var saved = Assert.Single(await dbContext.Deliveries.AsNoTracking()
            .Where(item => item.ReminderId == created.ReminderId)
            .ToListAsync(cancellationToken));
        Assert.Equal(delivery.Id, saved.Id);
        Assert.Equal(2, saved.Attempts);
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
        long chatId, CancellationToken cancellationToken)
    {
        var (teamId, adminId) = await CreateTeamAsync(cancellationToken);
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<RemindersDbContext>();
        var target = new ChannelTarget
        {
            Id = Guid.NewGuid(),
            TeamId = teamId,
            Type = ChannelType.Telegram,
            Address = chatId.ToString(CultureInfo.InvariantCulture),
            Title = "Тестовый чат",
            CreatedAt = factory.Clock.GetUtcNow().UtcDateTime
        };
        dbContext.ChannelTargets.Add(target);
        await dbContext.SaveChangesAsync(cancellationToken);

        return (teamId, adminId, target.Id);
    }

    private async Task<(Guid TeamId, Guid AdminId)> CreateTeamAsync(CancellationToken cancellationToken)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var authService = scope.ServiceProvider.GetRequiredService<AuthService>();
        var teamService = scope.ServiceProvider.GetRequiredService<TeamService>();
        var admin = await authService.RegisterAsync(new RegisterRequest
        {
            Email = $"worker-test-{Guid.NewGuid():N}@example.test",
            Password = "test-password-123"
        }, cancellationToken);
        var team = await teamService.CreateAsync(admin.Id, new TeamCreateRequest
        {
            Name = "Тестовая команда Worker"
        }, cancellationToken);

        return (team.TeamId, admin.Id);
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
