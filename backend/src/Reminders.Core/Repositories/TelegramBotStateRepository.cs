using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Reminders.Core.Database;
using Reminders.Core.Models;

namespace Reminders.Core.Repositories;

internal sealed class TelegramBotStateRepository : ITelegramBotStateRepository
{
    private const int BotStateId = 1;
    private const int LockCommandTimeoutSeconds = 5;
    private const long ReaderLockKey = 0x4C6F636B4B6579L;

    private readonly RemindersDbContext dbContext;
    private ReaderLease? activeLease;

    public TelegramBotStateRepository(RemindersDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        this.dbContext = dbContext;
    }

    public async Task<TelegramBotState> GetOrCreateAsync(CancellationToken cancellationToken)
    {
        if (activeLease is null || !activeLease.IsActive)
            throw new InvalidOperationException("Сначала захвати право чтения Telegram.");

        var state = await dbContext.TelegramBotStates.FindAsync(BotStateId, cancellationToken);
        if (state is not null)
            return state;

        state = new TelegramBotState { Id = BotStateId };
        dbContext.TelegramBotStates.Add(state);

        return state;
    }

    public async Task<ITelegramReaderLease?> TryAcquireReaderAsync(CancellationToken cancellationToken)
    {
        var connection = (NpgsqlConnection)dbContext.Database.GetDbConnection();
        if (connection.State != ConnectionState.Closed)
            throw new InvalidOperationException(
                "Для захвата читателя нужен отдельный scope с закрытым соединением."
            );

        await dbContext.Database.OpenConnectionAsync(cancellationToken);

        try
        {
            var acquired = await ExecuteLockCommandAsync(
                 connection,
                 "SELECT pg_try_advisory_lock(@lock_key)",
                 cancellationToken
             );

            if (acquired)
            {
                activeLease = new ReaderLease(dbContext, connection);
                return activeLease;
            }
        }
        catch
        {
            NpgsqlConnection.ClearPool(connection);
            await dbContext.Database.CloseConnectionAsync();
            throw;
        }

        await dbContext.Database.CloseConnectionAsync();
        return null;
    }

    private static async Task<bool> ExecuteLockCommandAsync(
        NpgsqlConnection connection,
        string sqlCommand,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sqlCommand, connection)
        {
            CommandTimeout = LockCommandTimeoutSeconds
        };

        command.Parameters.AddWithValue("lock_key", ReaderLockKey);

        return await command.ExecuteScalarAsync(cancellationToken) is true;
    }

    private sealed class ReaderLease : ITelegramReaderLease
    {
        private readonly RemindersDbContext dbContext;
        private readonly NpgsqlConnection connection;
        private readonly int processId;
        private readonly CancellationTokenSource lockLost = new();

        private bool disposed;

        public ReaderLease(RemindersDbContext dbContext, NpgsqlConnection connection)
        {
            this.dbContext = dbContext;
            this.connection = connection;
            processId = connection.ProcessID;

            LockLostToken = lockLost.Token;
            connection.StateChange += OnConnectionStateChanged;
        }

        public CancellationToken LockLostToken { get; }
        public bool IsActive => !disposed
            && !LockLostToken.IsCancellationRequested
            && connection.State == ConnectionState.Open
            && connection.ProcessID == processId;

        public async ValueTask DisposeAsync()
        {
            if (disposed)
                return;

            var ownsSession = IsActive;
            disposed = true;
            connection.StateChange -= OnConnectionStateChanged;

            try
            {
                if (ownsSession)
                    await ExecuteLockCommandAsync(
                        connection,
                        "SELECT pg_advisory_unlock(@lock_key)",
                        CancellationToken.None
                    );
            }
            catch
            {
                NpgsqlConnection.ClearPool(connection);
                throw;
            }
            finally
            {
                try
                {
                    await dbContext.Database.CloseConnectionAsync();
                }
                finally
                {
                    lockLost.Dispose();
                }
            }
        }

        private void OnConnectionStateChanged(object? sender, StateChangeEventArgs args)
        {
            if (args.CurrentState is ConnectionState.Closed or ConnectionState.Broken)
                lockLost.Cancel();
        }
    }
}
