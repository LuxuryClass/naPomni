using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Reminders.Core;
using Reminders.Core.Database;
using Reminders.Core.Repositories;
using Reminders.Worker.Tests.Infrastructure;

namespace Reminders.Worker.Tests.TelegramReceiverTests;

public class TelegramBotStateRepositoryTests : IClassFixture<PostgresFixture>
{
    private const long SavedOffset = 1234;
    private readonly PostgresFixture fixture;

    public TelegramBotStateRepositoryTests(PostgresFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task PassesReaderLockToSecondContextAndLoadsPersistedOffset()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var configuration = new ConfigurationManager { ["databaseUrl"] = fixture.ConnectionString };
        await using var provider = new ServiceCollection().AddCore(configuration).BuildServiceProvider();
        await using var firstScope = provider.CreateAsyncScope();
        await using var secondScope = provider.CreateAsyncScope();

        var firstContext = firstScope.ServiceProvider.GetRequiredService<RemindersDbContext>();
        var secondContext = secondScope.ServiceProvider.GetRequiredService<RemindersDbContext>();
        var firstRepository = firstScope.ServiceProvider.GetRequiredService<ITelegramBotStateRepository>();
        var secondRepository = secondScope.ServiceProvider.GetRequiredService<ITelegramBotStateRepository>();
        var firstUnitOfWork = firstScope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await using (var firstLease = await firstRepository.TryAcquireReaderAsync(cancellationToken))
        {
            Assert.NotNull(firstLease);

            using var competingClaimTimeout =
                CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            competingClaimTimeout.CancelAfter(TimeSpan.FromSeconds(10));

            await using var competingLease =
                await secondRepository.TryAcquireReaderAsync(competingClaimTimeout.Token);
            Assert.Null(competingLease);
            Assert.Equal(ConnectionState.Closed, secondContext.Database.GetDbConnection().State);

            await firstContext.TelegramBotStates.ExecuteDeleteAsync(cancellationToken);
            var state = await firstRepository.GetOrCreateAsync(cancellationToken);
            Assert.Equal(1, state.Id);
            Assert.Null(state.UpdatesOffset);
            Assert.Equal(EntityState.Added, firstContext.Entry(state).State);

            state.UpdatesOffset = SavedOffset;
            await firstUnitOfWork.SaveChangesAsync(cancellationToken);

            Assert.Equal(ConnectionState.Open, firstContext.Database.GetDbConnection().State);
        }

        Assert.Equal(ConnectionState.Closed, firstContext.Database.GetDbConnection().State);

        await using (var secondLease = await secondRepository.TryAcquireReaderAsync(cancellationToken))
        {
            Assert.NotNull(secondLease);

            var savedState = await secondRepository.GetOrCreateAsync(cancellationToken);
            Assert.Equal(1, savedState.Id);
            Assert.Equal(SavedOffset, savedState.UpdatesOffset);
            Assert.Equal(EntityState.Unchanged, secondContext.Entry(savedState).State);
        }

        Assert.Equal(ConnectionState.Closed, secondContext.Database.GetDbConnection().State);
    }

    [Fact]
    public async Task ReaderThatLostItsSessionCannotOverwriteTheNewReadersOffset()
    {
        const long initialOffset = 100;
        const long staleOffset = 150;
        const long newOffset = 200;
        var cancellationToken = TestContext.Current.CancellationToken;

        using var configuration = new ConfigurationManager { ["databaseUrl"] = fixture.ConnectionString };
        await using var provider = new ServiceCollection().AddCore(configuration).BuildServiceProvider();
        await using var firstScope = provider.CreateAsyncScope();
        await using var secondScope = provider.CreateAsyncScope();

        var firstContext = firstScope.ServiceProvider.GetRequiredService<RemindersDbContext>();
        var secondContext = secondScope.ServiceProvider.GetRequiredService<RemindersDbContext>();
        var firstRepository = firstScope.ServiceProvider.GetRequiredService<ITelegramBotStateRepository>();
        var secondRepository = secondScope.ServiceProvider.GetRequiredService<ITelegramBotStateRepository>();
        var firstUnitOfWork = firstScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var secondUnitOfWork = secondScope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await using var firstLease = await firstRepository.TryAcquireReaderAsync(cancellationToken);
        Assert.NotNull(firstLease);
        var firstState = await firstRepository.GetOrCreateAsync(cancellationToken);
        firstState.UpdatesOffset = initialOffset;
        await firstUnitOfWork.SaveChangesAsync(cancellationToken);

        var firstConnection = (NpgsqlConnection)firstContext.Database.GetDbConnection();
        var terminated = await secondContext.Database
            .SqlQuery<bool>($"SELECT pg_terminate_backend({firstConnection.ProcessID}, 5000) AS \"Value\"")
            .SingleAsync(cancellationToken);
        Assert.True(terminated);

        // Даем Npgsql обнаружить обрыв на исходном соединении до попытки сохранения через EF
        if (firstConnection.State == ConnectionState.Open)
        {
            await using var probe = new NpgsqlCommand("SELECT 1", firstConnection);
            await Assert.ThrowsAnyAsync<NpgsqlException>(() => probe.ExecuteScalarAsync(cancellationToken));
        }
        Assert.True(firstLease.LockLostToken.IsCancellationRequested);

        await using var secondLease = await secondRepository.TryAcquireReaderAsync(cancellationToken);
        Assert.NotNull(secondLease);
        var secondState = await secondRepository.GetOrCreateAsync(cancellationToken);
        Assert.Equal(initialOffset, secondState.UpdatesOffset);
        secondState.UpdatesOffset = newOffset;
        await secondUnitOfWork.SaveChangesAsync(cancellationToken);

        // Используем токен теста, чтобы отмена LockLostToken не скрыла повторное открытие соединения.
        firstState.UpdatesOffset = staleOffset;
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => firstUnitOfWork.SaveChangesAsync(cancellationToken));

        await using var verificationScope = provider.CreateAsyncScope();
        var verificationContext = verificationScope.ServiceProvider.GetRequiredService<RemindersDbContext>();
        var persistedState = await verificationContext.TelegramBotStates.SingleAsync(cancellationToken);
        Assert.Equal(newOffset, persistedState.UpdatesOffset);
    }
}
