using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Reminders.Core;
using Reminders.Core.Models;
using Reminders.Core.Services.Background;
using Reminders.Core.Utils;
using Reminders.Worker.Tests.Infrastructure;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace Reminders.Worker.Tests.DispatcherTests;

public class ChannelRoutingTests : IClassFixture<PostgresFixture>
{
    private readonly PostgresFixture fixture;

    public ChannelRoutingTests(PostgresFixture fixture)
    {
        this.fixture = fixture;
    }

    [Theory]
    [InlineData(ChannelType.Telegram, DeliveryStatus.Delivered)]
    [InlineData((ChannelType)999, DeliveryStatus.Failed)]
    public async Task DispatchesOnlyThroughTheRegisteredChannel(ChannelType type, DeliveryStatus expectedStatus)
    {
        var token = TestContext.Current.CancellationToken;
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 6, 9, 30, 0, TimeSpan.Zero));
        var now = clock.GetUtcNow().UtcDateTime;
        var deliveryId = await SeedAsync(type, now, token);
        var bot = Substitute.For<ITelegramBotClient>();
        bot.SendRequest(Arg.Any<SendMessageRequest>(), Arg.Any<CancellationToken>()).Returns(new Message());

        var builder = CreateBuilder(clock);
        builder.Services.AddSingleton(bot);
        using var host = builder.Build();

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var dispatcher = scope.ServiceProvider.GetRequiredService<DispatcherService>();
            var claimed = Assert.Single(await dispatcher.ClaimDueAsync(1, token));
            Assert.Equal(deliveryId, claimed.Id);
            await dispatcher.DispatchAsync(claimed, token);
        }

        await using var db = fixture.CreateDbContext();
        var saved = await db.Deliveries.SingleAsync(token);
        Assert.Equal(expectedStatus, saved.Status);
        Assert.Null(saved.LeaseToken);
        Assert.Null(saved.LockedUntil);

        if (expectedStatus == DeliveryStatus.Delivered)
        {
            await bot.Received(1).SendRequest(Arg.Any<SendMessageRequest>(), Arg.Any<CancellationToken>());
            Assert.Equal(now, saved.DeliveredAt);
            Assert.Null(saved.LastError);
        }
        else
        {
            await bot.DidNotReceive().SendRequest(Arg.Any<SendMessageRequest>(), Arg.Any<CancellationToken>());
            Assert.Null(saved.DeliveredAt);
            Assert.Contains("не зарегистрирован отправитель", saved.LastError);
            Assert.Null((await db.ChannelTargets.SingleAsync(token)).BrokenReason);
        }
    }

    [Fact]
    public async Task InvalidBotConfigurationFailsBeforeClaimingDelivery()
    {
        var token = TestContext.Current.CancellationToken;
        var clock = new FakeTimeProvider();
        await SeedAsync(ChannelType.Telegram, clock.GetUtcNow().UtcDateTime, token);
        var builder = CreateBuilder(clock);
        builder.Configuration["Telegram:BotToken"] = "123:";
        using var host = builder.Build();
        await using var scope = host.Services.CreateAsyncScope();

        var error = Assert.Throws<InvalidOperationException>(
            () => scope.ServiceProvider.GetRequiredService<DispatcherService>());
        Assert.Contains("Telegram__BotToken", error.Message);

        await using var db = fixture.CreateDbContext();
        var saved = await db.Deliveries.SingleAsync(token);
        Assert.Equal(DeliveryStatus.Pending, saved.Status);
        Assert.Equal(0, saved.Attempts);
        Assert.Null(saved.LeaseToken);
    }

    private HostApplicationBuilder CreateBuilder(TimeProvider clock)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.Configuration["databaseUrl"] = fixture.ConnectionString;
        builder.Configuration["App:BaseUrl"] = "https://napomni.example.test";
        builder.Services.AddSingleton(clock);
        builder.Services.AddCore(builder.Configuration);
        return builder;
    }

    private async Task<Guid> SeedAsync(ChannelType type, DateTime now, CancellationToken token)
    {
        await using var db = fixture.CreateDbContext();
        await db.Teams.ExecuteDeleteAsync(token);
        var team = new Team { Id = Guid.NewGuid(), Name = "Команда", CreatedAt = now };
        var target = new ChannelTarget
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            Type = type,
            Address = "-405",
            Title = "Чат",
            CreatedAt = now
        };
        var delivery = new Delivery
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            TargetId = target.Id,
            Title = "Встреча",
            ScheduledAt = now,
            Status = DeliveryStatus.Pending,
            NextAttemptAt = now,
            CreatedAt = now
        };
        db.AddRange(team, target, delivery);
        await db.SaveChangesAsync(token);
        return delivery.Id;
    }
}
