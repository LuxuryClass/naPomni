using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Data;

namespace Reminders.Core.Database;

internal class PostgresSessionLock
{
    private const int LockCommandTimeoutSeconds = 5;

    private readonly RemindersDbContext dbContext;
    private readonly PostgresSessionConnectionInterceptor connectionInterceptor;
    private bool leaseInProgress;

    public PostgresSessionLock(RemindersDbContext dbContext, PostgresSessionConnectionInterceptor interceptor)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(interceptor);

        this.dbContext = dbContext;
        connectionInterceptor = interceptor;
    }

    public async Task<PostgresSessionLease?> TryAcquireAsync(long key, CancellationToken cancellationToken)
    {
        if (Interlocked.CompareExchange(ref leaseInProgress, true, false))
            throw new InvalidOperationException("В этом контексте уже выполняется операция с сессионной блокировкой.");

        var shouldCloseConnection = false;
        IDisposable? reopeningProtection = null;
        PostgresSessionLease? lease = null;

        try
        {
            var connection = (NpgsqlConnection)dbContext.Database.GetDbConnection();
            if (connection.State != ConnectionState.Closed)
                throw new InvalidOperationException("Для блокировки нужен контекст с закрытым соединением.");

            shouldCloseConnection = true;
            await dbContext.Database.OpenConnectionAsync(cancellationToken);
            var processId = connection.ProcessID;

            try
            {
                var acquired = await ExecuteLockCommandAsync(
                    connection, "SELECT pg_try_advisory_lock(@lock_key)", key, cancellationToken);

                if (!acquired)
                    return null;

                reopeningProtection = connectionInterceptor.PreventReopening(connection);
                lease = new PostgresSessionLease(
                    connection,
                    processId,
                    lockWasLost => ReleaseLeaseAsync(
                        connection,
                        processId,
                        key,
                        reopeningProtection,
                        lockWasLost)
                );
                return lease;
            }
            catch
            {
                NpgsqlConnection.ClearPool(connection);
                throw;
            }
        }
        finally
        {
            if (lease is null)
                await ReleaseConnectionAsync(reopeningProtection, shouldCloseConnection);
        }
    }
    private async ValueTask ReleaseLeaseAsync(
        NpgsqlConnection connection,
        int processId,
        long key,
        IDisposable reopeningProtection,
        bool lockWasLost)
    {
        bool unlocked;
        try
        {
            if (lockWasLost
                || connection.State != ConnectionState.Open
                || connection.ProcessID != processId)
                return;

            unlocked = await ExecuteLockCommandAsync(
                connection,
                "SELECT pg_advisory_unlock(@lock_key)",
                key,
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
            await ReleaseConnectionAsync(reopeningProtection);
        }

        if (!unlocked)
            throw new InvalidOperationException("Сессия PostgreSQL не удерживает указанную блокировку.");
    }

    private async ValueTask ReleaseConnectionAsync(
        IDisposable? reopeningProtection,
        bool shouldCloseConnection = true)
    {
        try
        {
            if (shouldCloseConnection)
                await dbContext.Database.CloseConnectionAsync();
        }
        finally
        {
            reopeningProtection?.Dispose();
            Volatile.Write(ref leaseInProgress, false);
        }
    }

    private static async Task<bool> ExecuteLockCommandAsync(
        NpgsqlConnection connection,
        string sql,
        long key,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection)
        {
            CommandTimeout = LockCommandTimeoutSeconds
        };
        command.Parameters.AddWithValue("lock_key", key);

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is bool succeeded
            ? succeeded
            : throw new InvalidOperationException("PostgreSQL не вернул результат операции с сессионной блокировкой.");
    }
}
