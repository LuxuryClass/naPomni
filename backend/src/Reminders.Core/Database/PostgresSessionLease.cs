using System.Data;
using Npgsql;

namespace Reminders.Core.Database;

internal sealed class PostgresSessionLease : ISessionLease
{
    private readonly NpgsqlConnection connection;
    private readonly int processId;
    private readonly Func<bool, ValueTask> releaseAsync;
    private readonly CancellationTokenSource lockLost = new();
    private readonly Lock cancellationGate = new();
    private Task cancellationCallbacks = Task.CompletedTask;
    private bool disposed;

    public PostgresSessionLease(
        NpgsqlConnection connection,
        int processId,
        Func<bool, ValueTask> releaseAsync)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(releaseAsync);

        this.connection = connection;
        this.processId = processId;
        this.releaseAsync = releaseAsync;

        LockLostToken = lockLost.Token;

        connection.StateChange += OnConnectionStateChanged;

        if (connection.State != ConnectionState.Open)
            SignalLockLost();
    }

    public CancellationToken LockLostToken { get; }

    public bool IsActive => !Volatile.Read(ref disposed) && OwnsSession;

    private bool OwnsSession => !LockLostToken.IsCancellationRequested
        && connection.State == ConnectionState.Open
        && connection.ProcessID == processId;

    public async ValueTask DisposeAsync()
    {
        Task callbacks;
        lock (cancellationGate)
        {
            if (disposed)
                return;

            Volatile.Write(ref disposed, true);
            callbacks = cancellationCallbacks;
        }

        connection.StateChange -= OnConnectionStateChanged;

        try
        {
            await callbacks;
        }
        finally
        {
            lockLost.Dispose();
            await releaseAsync(LockLostToken.IsCancellationRequested);
        }
    }

    private void OnConnectionStateChanged(
        object? sender,
        StateChangeEventArgs args)
    {
        if (args.CurrentState is ConnectionState.Closed or ConnectionState.Broken)
            SignalLockLost();
    }

    private void SignalLockLost()
    {
        lock (cancellationGate)
        {
            if (!disposed && !LockLostToken.IsCancellationRequested)
                cancellationCallbacks = lockLost.CancelAsync();
        }
    }
}
