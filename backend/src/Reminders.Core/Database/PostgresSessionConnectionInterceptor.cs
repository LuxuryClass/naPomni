using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;
using System.Runtime.CompilerServices;

namespace Reminders.Core.Database
{
    internal sealed class PostgresSessionConnectionInterceptor : DbConnectionInterceptor
    {
        private readonly ConditionalWeakTable<DbConnection, ReopeningProtection> protectedConnections = new();

        public IDisposable PreventReopening(DbConnection connection)
        {
            var protection = new ReopeningProtection(this, connection);
            if (!protectedConnections.TryAdd(connection, protection))
                throw new InvalidOperationException("Это соединение уже защищено от повторного открытия.");

            return protection;
        }

        public override InterceptionResult ConnectionOpening(
            DbConnection connection, 
            ConnectionEventData eventData, 
            InterceptionResult result)
        {
            EnsureOpeningAllowed(connection);
            return result;
        }

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, 
            ConnectionEventData eventData, 
            InterceptionResult result, 
            CancellationToken cancellationToken = default)
        {
            EnsureOpeningAllowed(connection);
            return ValueTask.FromResult(result);
        }

        private void EnsureOpeningAllowed(DbConnection connection)
        {
            if (protectedConnections.TryGetValue(connection, out _))
                throw new InvalidOperationException("Нельзя повторно открыть соединение до завершения его блокировки.");
        }

        private sealed class ReopeningProtection : IDisposable
        {
            private readonly PostgresSessionConnectionInterceptor interceptor;
            private DbConnection? protectedConnection;

            public ReopeningProtection(PostgresSessionConnectionInterceptor interceptor, DbConnection connection)
            {
                this.interceptor = interceptor;
                protectedConnection = connection;
            }

            public void Dispose()
            {
                var releasedConnection = Interlocked.Exchange(ref protectedConnection, null);
                if (releasedConnection is not null)
                    interceptor.protectedConnections.Remove(releasedConnection);
            }
        }
    }
}
