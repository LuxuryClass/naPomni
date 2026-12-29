using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Reminders.Core.Integrations;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Services.Background;
using Reminders.Core.Utils;
using Reminders.Worker.Tests.Infrastructure;

namespace Reminders.Worker.Tests.DispatcherTests;

public class DetachedTargetTests : IClassFixture<PostgresFixture>
{
    private static readonly DateTime UtcNow = new(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);

    private readonly PostgresFixture fixture;

    public DetachedTargetTests(PostgresFixture fixture)
    {
        this.fixture = fixture;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailsClaimedDeliveryWithoutSendingOrRetryingWhenTargetIsDetached(bool addReplacement)
    {
        var token = TestContext.Current.CancellationToken;
        var delivery = await SeedDeliveryAsync(token);
        var clock = new FakeTimeProvider(new DateTimeOffset(UtcNow));
        var sender = Substitute.For<IChannelSender>();
        await using var workerContext = fixture.CreateDbContext();
        var dispatcher = new DispatcherService(
            new DeliveryRepository(workerContext),
            new ChannelRepository(workerContext),
            new ReminderRepository(workerContext),
            new ChannelRegistry(
                new Dictionary<ChannelType, Func<IChannelSender>> { [ChannelType.Telegram] = () => sender },
                new Dictionary<ChannelType, Func<IChannelConnector>>()),
            clock,
            NullLogger<DispatcherService>.Instance,
            TimeSpan.FromMinutes(2),
            TimeSpan.FromSeconds(20),
            new Uri("https://napomni.example.test")
        );

        var claimed = Assert.Single(await dispatcher.ClaimDueAsync(1, token));
        Assert.Equal(delivery.Id, claimed.Id);
        Assert.Equal(DeliveryStatus.Sending, claimed.Status);

        // Администратор меняет привязку после захвата доставки, до проверки адресата.
        await using (var adminContext = fixture.CreateDbContext())
        {
            var channels = new ChannelRepository(adminContext);
            await using var transaction = await adminContext.Database.BeginTransactionAsync(token);
            Assert.True(await channels.DetachTargetAsync(delivery.TeamId, delivery.TargetId, UtcNow, token));
            if (addReplacement)
            {
                channels.AddTarget(CreateTarget(delivery.TeamId, "-404", UtcNow));
                await adminContext.SaveChangesAsync(token);
            }

            await transaction.CommitAsync(token);
        }

        await dispatcher.DispatchAsync(claimed, token);

        await sender.DidNotReceive().SendAsync(
            Arg.Any<string>(), Arg.Any<ChannelMessage>(), Arg.Any<CancellationToken>());

        await using var verificationContext = fixture.CreateDbContext();
        var saved = await verificationContext.Deliveries.SingleAsync(item => item.Id == delivery.Id, token);
        Assert.Equal(delivery.TargetId, saved.TargetId);
        Assert.Equal(DeliveryStatus.Failed, saved.Status);
        Assert.Equal(1, saved.Attempts);
        Assert.Equal("Чат доставки не найден.", saved.LastError);
        Assert.Null(saved.DeliveredAt);
        Assert.Null(saved.LeaseToken);
        Assert.Null(saved.LockedUntil);

        clock.Advance(TimeSpan.FromDays(1));
        Assert.Empty(await dispatcher.ClaimDueAsync(1, token));
        var repository = new DeliveryRepository(verificationContext);
        Assert.False(await repository.TryRequeueFailedAsync(
            saved.TeamId, saved.Id, saved.Attempts, clock.GetUtcNow().UtcDateTime, token));
    }

    private async Task<Delivery> SeedDeliveryAsync(CancellationToken token)
    {
        await using var db = fixture.CreateDbContext();

        // Оба варианта используют один контейнер, а Dispatcher выбирает из всей очереди.
        await db.Deliveries.ExecuteDeleteAsync(token);
        await db.Teams.ExecuteDeleteAsync(token);

        var createdAt = UtcNow.AddMinutes(-1);
        var team = new Team { Id = Guid.NewGuid(), Name = "Тестовая команда", CreatedAt = createdAt };
        var target = CreateTarget(team.Id, "-403", createdAt);
        var delivery = new Delivery
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            TargetId = target.Id,
            Title = "Тестовая доставка",
            ScheduledAt = UtcNow,
            Status = DeliveryStatus.Pending,
            NextAttemptAt = UtcNow,
            CreatedAt = createdAt
        };

        db.AddRange(team, target, delivery);
        await db.SaveChangesAsync(token);
        return delivery;
    }

    private static ChannelTarget CreateTarget(Guid teamId, string address, DateTime createdAt)
    {
        return new ChannelTarget
        {
            Id = Guid.NewGuid(),
            TeamId = teamId,
            Type = ChannelType.Telegram,
            Address = address,
            Title = $"Тестовый чат {address}",
            CreatedAt = createdAt
        };
    }
}
