using System.Collections.Concurrent;
using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Reminders.Core.Integrations;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Services.Background;
using Reminders.Core.Utils;
using Reminders.Worker.Jobs;

namespace Reminders.Worker.Tests.DispatcherTests;

public class DispatcherJobTests
{
    private const int MaxParallelSends = 2;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task SendsTwoDeliveriesConcurrentlyAndStartsThirdInNextPass()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var timeProvider = new ObservablePollTimeProvider();
        timeProvider.SetUtcNow(new DateTimeOffset(2026, 12, 6, 9, 30, 0, TimeSpan.Zero));
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var teamId = Guid.NewGuid();
        var reminderId = Guid.NewGuid();
        var utcReminderId = Guid.NewGuid();
        Guid?[] reminderIds = [reminderId, utcReminderId, null];
        var targets = new[] { "-301", "-302", "-303" }
            .Select(address => new ChannelTarget
            {
                Id = Guid.NewGuid(),
                TeamId = teamId,
                Address = address,
                Type = ChannelType.Telegram
            })
            .ToArray();
        var deliveries = targets.Select((target, index) => new Delivery
        {
            Id = Guid.NewGuid(),
            TeamId = target.TeamId,
            TargetId = target.Id,
            ReminderId = reminderIds[index],
            Title = "Тестовое напоминание",
            ScheduledAt = utcNow,
            Status = DeliveryStatus.Sending,
            Attempts = 1,
            LeaseToken = Guid.NewGuid()
        }).ToArray();

        var pending = new ConcurrentQueue<Delivery>(deliveries);
        var claimLimits = new ConcurrentQueue<int>();
        var thirdSaved = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var deliveryRepository = Substitute.For<IDeliveryRepository>();
        deliveryRepository.ClaimDueAsync(
            Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>()
        ).Returns(call =>
        {
            var limit = call.ArgAt<int>(2);
            claimLimits.Enqueue(limit);

            var batch = new List<Delivery>();
            while (batch.Count < limit && pending.TryDequeue(out var delivery))
            {
                delivery.LockedUntil = call.ArgAt<DateTime>(1);
                batch.Add(delivery);
            }

            return Task.FromResult<IReadOnlyList<Delivery>>(batch);
        });

        deliveryRepository.TryMarkDeliveredAsync(
            Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>()
        ).Returns(call =>
        {
            if (call.ArgAt<Guid>(0) == deliveries[2].Id)
                thirdSaved.TrySetResult();

            return true;
        });

        var channelRepository = Substitute.For<IChannelRepository>();
        var targetsById = targets.ToDictionary(target => target.Id);
        channelRepository.FindTargetAsync(teamId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult<ChannelTarget?>(targetsById[call.ArgAt<Guid>(1)]));

        var reminderRepository = Substitute.For<IReminderRepository>();
        reminderRepository.FindByIdAsync(teamId, reminderId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Reminder?>(new Reminder { TimeZoneId = "Asia/Yekaterinburg" }));
        reminderRepository.FindByIdAsync(teamId, utcReminderId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Reminder?>(new Reminder { TimeZoneId = TimeZoneInfo.Utc.Id }));

        var startedSends = Channel.CreateUnbounded<string>();
        var messagesByAddress = new ConcurrentDictionary<string, ChannelMessage>();
        var finishFirstBatch = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var channelSender = Substitute.For<IChannelSender>();
        channelSender.SendAsync(
            Arg.Any<string>(), Arg.Any<ChannelMessage>(), Arg.Any<CancellationToken>()
        ).Returns(async call =>
        {
            var address = call.ArgAt<string>(0);
            messagesByAddress[address] = call.ArgAt<ChannelMessage>(1);
            startedSends.Writer.TryWrite(address);

            if (address != targets[2].Address)
                await finishFirstBatch.Task.WaitAsync(call.ArgAt<CancellationToken>(2));

            return SendResult.Success();
        });

        var registry = new ChannelRegistry(
            new Dictionary<ChannelType, Func<IChannelSender>> { [ChannelType.Telegram] = () => channelSender },
            new Dictionary<ChannelType, Func<IChannelConnector>>());
        var serviceInstances = 0;
        await using var services = new ServiceCollection()
            .AddScoped<DispatcherService>(_ =>
            {
                Interlocked.Increment(ref serviceInstances);
                return new DispatcherService(
                    deliveryRepository,
                    channelRepository,
                    reminderRepository,
                    registry,
                    timeProvider,
                    NullLogger<DispatcherService>.Instance,
                    LeaseDuration,
                    SendTimeout,
                    new Uri("https://napomni.example.test")
                );
            })
            .BuildServiceProvider(validateScopes: true);

        using var job = new DispatcherJob(
            PollInterval,
            timeProvider,
            NullLogger<DispatcherJob>.Instance,
            services.GetRequiredService<IServiceScopeFactory>(),
            MaxParallelSends
        );

        Task<string> WaitForSendAsync() => startedSends.Reader.ReadAsync(cancellationToken)
            .AsTask().WaitAsync(TestTimeout, cancellationToken);

        await job.StartAsync(cancellationToken);
        try
        {
            var firstAddress = await WaitForSendAsync();
            Assert.Equal(new[] { MaxParallelSends }, claimLimits.ToArray());

            var secondAddress = await WaitForSendAsync();
            Assert.Equal(
                new[] { targets[0].Address, targets[1].Address }.Order(),
                new[] { firstAddress, secondAddress }.Order()
            );
            Assert.False(startedSends.Reader.TryPeek(out _));
            Assert.False(timeProvider.PollStarted.IsCompleted);
            Assert.Equal(3, Volatile.Read(ref serviceInstances));

            finishFirstBatch.SetResult();
            await timeProvider.PollStarted.WaitAsync(TestTimeout, cancellationToken);

            Assert.Equal(new[] { MaxParallelSends }, claimLimits.ToArray());
            Assert.False(startedSends.Reader.TryPeek(out _));

            timeProvider.Advance(PollInterval);
            Assert.Equal(targets[2].Address, await WaitForSendAsync());
            await thirdSaved.Task.WaitAsync(TestTimeout, cancellationToken);

            Assert.Equal(new[] { MaxParallelSends, MaxParallelSends }, claimLimits.ToArray());
            Assert.Equal(5, Volatile.Read(ref serviceInstances));

            var linkedMessage = messagesByAddress[targets[0].Address];
            Assert.Equal(deliveries[0].Title, linkedMessage.Title);
            Assert.Equal(utcNow, linkedMessage.ScheduledAt.UtcDateTime);
            Assert.Equal(TimeSpan.FromHours(5), linkedMessage.ScheduledAt.Offset);
            Assert.False(linkedMessage.IsFallbackTime);
            Assert.Equal($"https://napomni.example.test/teams/{teamId:D}/reminders", linkedMessage.ReminderUri?.AbsoluteUri);

            var utcMessage = messagesByAddress[targets[1].Address];
            Assert.Equal(utcNow, utcMessage.ScheduledAt.UtcDateTime);
            Assert.Equal(TimeSpan.Zero, utcMessage.ScheduledAt.Offset);
            Assert.False(utcMessage.IsFallbackTime);

            var unlinkedMessage = messagesByAddress[targets[2].Address];
            Assert.Equal(deliveries[2].Title, unlinkedMessage.Title);
            Assert.Equal(utcNow, unlinkedMessage.ScheduledAt.UtcDateTime);
            Assert.Equal(TimeSpan.Zero, unlinkedMessage.ScheduledAt.Offset);
            Assert.True(unlinkedMessage.IsFallbackTime);
            Assert.Null(unlinkedMessage.ReminderUri);
        }
        finally
        {
            var stop = job.StopAsync(cancellationToken);
            finishFirstBatch.TrySetResult();
            await stop.WaitAsync(TestTimeout, cancellationToken);
        }
    }

    private sealed class ObservablePollTimeProvider : FakeTimeProvider
    {
        private readonly TaskCompletionSource pollStarted =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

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
