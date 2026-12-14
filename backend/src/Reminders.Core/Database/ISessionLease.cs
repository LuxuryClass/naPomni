namespace Reminders.Core.Database;

public interface ISessionLease : IAsyncDisposable
{
    CancellationToken LockLostToken { get; }
}
