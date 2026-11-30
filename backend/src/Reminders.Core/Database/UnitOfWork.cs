namespace Reminders.Core.Database;

public class UnitOfWork : IUnitOfWork
{
    private readonly RemindersDbContext dbContext;

    public UnitOfWork(RemindersDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        this.dbContext = dbContext;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        return dbContext.SaveChangesAsync(cancellationToken);
    }
}
