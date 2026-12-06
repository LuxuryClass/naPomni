using Microsoft.EntityFrameworkCore.Storage;

namespace Reminders.Core.Database;

public interface ITransactionalUnitOfWork : IUnitOfWork
{
    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken);
}
