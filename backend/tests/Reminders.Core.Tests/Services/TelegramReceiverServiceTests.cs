using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Reminders.Core.Database;
using Reminders.Core.Integrations;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Services;
using Reminders.Core.Services.Background;
using Reminders.Core.Utils;

namespace Reminders.Core.Tests.Services;

public class TelegramReceiverServiceTests
{
    private static readonly DateTime UtcNow = new(2025, 1, 15, 10, 0, 0, DateTimeKind.Utc);
    private static readonly ChannelBindingRequest Request = new(
        ChannelType.Telegram, "-123456789", "Тестовый чат", "binding-code"
    );

    private readonly ITelegramBotStateRepository stateRepository = Substitute.For<ITelegramBotStateRepository>();
    private readonly IChannelUpdatesReader updatesReader = Substitute.For<IChannelUpdatesReader>();
    private readonly IChannelRepository channelRepository = Substitute.For<IChannelRepository>();
    private readonly ITransactionalUnitOfWork unitOfWork = Substitute.For<ITransactionalUnitOfWork>();
    private readonly IDbContextTransaction transaction = Substitute.For<IDbContextTransaction>();
    private readonly ISessionLease lease = Substitute.For<ISessionLease>();
    private readonly TelegramBotState state = new() { Id = 1 };
    private readonly FakeTimeProvider timeProvider = new(new DateTimeOffset(UtcNow));
    private readonly TelegramReceiverService receiver;

    public TelegramReceiverServiceTests()
    {
        stateRepository.TryAcquireReaderAsync(Arg.Any<CancellationToken>()).Returns(lease);
        stateRepository.GetOrCreateAsync(Arg.Any<CancellationToken>()).Returns(state);

        channelRepository.ListTargetsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<ChannelTarget>());
        unitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(transaction);
        receiver = new TelegramReceiverService(
            stateRepository,
            updatesReader,
            new ChannelBindingService(channelRepository, timeProvider),
            unitOfWork,
            timeProvider,
            TimeSpan.FromHours(48)
        );
    }

    [Fact]
    public async Task SkipsReadingWhenAnotherWorkerHoldsTheLease()
    {
        stateRepository.TryAcquireReaderAsync(Arg.Any<CancellationToken>()).Returns((ISessionLease?)null);

        await receiver.ReceiveAsync(TestContext.Current.CancellationToken);

        await stateRepository.DidNotReceive().GetOrCreateAsync(Arg.Any<CancellationToken>());
        await updatesReader.DidNotReceive().ReadAsync(Arg.Any<long?>(), Arg.Any<CancellationToken>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null, null, null)]
    [InlineData(950001L, null, null)]
    [InlineData(950001L, 47, 950001L)]
    [InlineData(950001L, 48, null)]
    [InlineData(950001L, 240, null)]
    public async Task ReadsFromExpectedOffsetAndKeepsStateWhenNoUpdatesArrive(
        long? savedOffset, int? idleHours, long? expectedOffset)
    {
        DateTime? lastUpdateAt = idleHours is int hours ? UtcNow.AddHours(-hours) : null;
        state.UpdatesOffset = savedOffset;
        state.LastUpdateAt = lastUpdateAt;
        SetUpUpdates();

        await receiver.ReceiveAsync(TestContext.Current.CancellationToken);

        await AssertSingleReadAsync(expectedOffset);
        Assert.Equal(savedOffset, state.UpdatesOffset);
        Assert.Equal(lastUpdateAt, state.LastUpdateAt);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await lease.Received(1).DisposeAsync();
    }

    [Fact]
    public async Task AcceptsLowerUpdateIdAfterOffsetExpires()
    {
        state.UpdatesOffset = 950001;
        state.LastUpdateAt = UtcNow.AddDays(-10);
        SetUpUpdates(new ChannelUpdate(120000, null));

        await receiver.ReceiveAsync(TestContext.Current.CancellationToken);

        await AssertSingleReadAsync(null);
        Assert.Equal(120001L, state.UpdatesOffset);
        Assert.Equal(UtcNow, state.LastUpdateAt);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task StagesBindingAndAdvancesOffsetBeforeASingleSave()
    {
        var binding = new ChannelBinding
        {
            Id = Guid.NewGuid(),
            TeamId = Guid.NewGuid(),
            Type = Request.Type,
            CodeHash = SecretTokens.Hash(Request.Code),
            CreatedAt = UtcNow.AddMinutes(-10),
            ExpiresAt = UtcNow.AddMinutes(50)
        };
        channelRepository.FindBindingForUpdateAsync(binding.CodeHash, Arg.Any<CancellationToken>())
            .Returns(binding);
        SetUpUpdates(new ChannelUpdate(100, Request));

        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            channelRepository.Received(1).AddTarget(Arg.Is<ChannelTarget>(target =>
                target.TeamId == binding.TeamId && target.Address == Request.Address));
            Assert.Equal(UtcNow, binding.UsedAt);
            Assert.Equal(101L, state.UpdatesOffset);
            Assert.Equal(UtcNow, state.LastUpdateAt);
            return Task.CompletedTask;
        });

        await receiver.ReceiveAsync(TestContext.Current.CancellationToken);

        await unitOfWork.Received(1).BeginTransactionAsync(Arg.Any<CancellationToken>());
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await transaction.Received(1).CommitAsync(Arg.Any<CancellationToken>());
        await transaction.Received(1).DisposeAsync();
        await lease.Received(1).DisposeAsync();
    }

    [Fact]
    public async Task AdvancesOffsetEvenWhenBindingCodeIsUnknown()
    {
        channelRepository.FindBindingForUpdateAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((ChannelBinding?)null);
        SetUpUpdates(new ChannelUpdate(100, Request));

        await receiver.ReceiveAsync(TestContext.Current.CancellationToken);

        await channelRepository.Received(1).FindBindingForUpdateAsync(
            SecretTokens.Hash(Request.Code), Arg.Any<CancellationToken>());
        channelRepository.DidNotReceive().AddTarget(Arg.Any<ChannelTarget>());
        Assert.Equal(101L, state.UpdatesOffset);
        Assert.Equal(UtcNow, state.LastUpdateAt);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SavesEachNewUpdateInOrderAndSkipsOldAndDuplicateIds()
    {
        state.UpdatesOffset = 100;
        state.LastUpdateAt = UtcNow.AddHours(-1);
        SetUpUpdates(
            new ChannelUpdate(103, null),
            new ChannelUpdate(99, Request),
            new ChannelUpdate(100, null),
            new ChannelUpdate(100, null),
            new ChannelUpdate(101, null)
        );
        var savedStates = new List<(long? Offset, DateTime? LastUpdateAt)>();
        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            savedStates.Add((state.UpdatesOffset, state.LastUpdateAt));
            timeProvider.Advance(TimeSpan.FromSeconds(1));
            return Task.CompletedTask;
        });

        await receiver.ReceiveAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new (long?, DateTime?)[]
        {
            (101, UtcNow),
            (102, UtcNow.AddSeconds(1)),
            (104, UtcNow.AddSeconds(2))
        }, savedStates);
        await unitOfWork.DidNotReceive().BeginTransactionAsync(Arg.Any<CancellationToken>());
        await channelRepository.DidNotReceive().FindBindingForUpdateAsync(
            Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancelsReadingAndReleasesLeaseWhenLockIsLostOrWorkerStops(bool loseLock)
    {
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var lockLost = new CancellationTokenSource();
        lease.LockLostToken.Returns(lockLost.Token);
        updatesReader.ReadAsync(Arg.Any<long?>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var readToken = call.Arg<CancellationToken>();
            if (loseLock)
                lockLost.Cancel();
            else
                stopping.Cancel();

            Assert.True(readToken.IsCancellationRequested);
            return Task.FromResult<IReadOnlyList<ChannelUpdate>>([new ChannelUpdate(100, Request)]);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => receiver.ReceiveAsync(stopping.Token));

        await channelRepository.DidNotReceive().FindBindingForUpdateAsync(
            Arg.Any<string>(), Arg.Any<CancellationToken>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await lease.Received(1).DisposeAsync();
    }

    [Fact]
    public async Task ReleasesLeaseWithoutSavingWhenTelegramIsUnavailable()
    {
        var error = new HttpRequestException("Telegram недоступен.");
        updatesReader.ReadAsync(Arg.Any<long?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<IReadOnlyList<ChannelUpdate>>(error));

        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => receiver.ReceiveAsync(TestContext.Current.CancellationToken));

        Assert.Same(error, exception);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await lease.Received(1).DisposeAsync();
    }

    [Fact]
    public async Task StopsBeforeTheNextUpdateAndReleasesLeaseWhenSavingFails()
    {
        SetUpUpdates(new ChannelUpdate(100, Request), new ChannelUpdate(101, Request));
        var error = new InvalidOperationException("Ошибка сохранения.");
        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException(error));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => receiver.ReceiveAsync(TestContext.Current.CancellationToken));

        Assert.Same(error, exception);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
        await transaction.Received(1).DisposeAsync();
        await channelRepository.Received(1).FindBindingForUpdateAsync(
            Arg.Any<string>(), Arg.Any<CancellationToken>());
        await lease.Received(1).DisposeAsync();
    }

    [Fact]
    public async Task ReleasesLeaseWithoutSavingWhenNextOffsetOverflows()
    {
        SetUpUpdates(new ChannelUpdate(long.MaxValue, null));

        await Assert.ThrowsAsync<OverflowException>(
            () => receiver.ReceiveAsync(TestContext.Current.CancellationToken));

        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await lease.Received(1).DisposeAsync();
    }

    private void SetUpUpdates(params ChannelUpdate[] updates)
    {
        updatesReader.ReadAsync(Arg.Any<long?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<ChannelUpdate>>(updates));
    }

    private async Task AssertSingleReadAsync(long? expectedOffset)
    {
        await updatesReader.Received(1).ReadAsync(Arg.Any<long?>(), Arg.Any<CancellationToken>());
        await updatesReader.Received().ReadAsync(expectedOffset, Arg.Any<CancellationToken>());
    }
}
