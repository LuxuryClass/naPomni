using Microsoft.EntityFrameworkCore;
using Reminders.Core.Database;
using Reminders.Core.Models;

namespace Reminders.Core.Repositories;

public class UserRepository : IUserRepository
{
    private readonly RemindersDbContext dbContext;

    public UserRepository(RemindersDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public Task<bool> IsActiveAsync(Guid userId, CancellationToken cancellationToken)
    {
        return dbContext.Users.AnyAsync(user => user.Id == userId && user.DeactivatedAt == null, cancellationToken);
    }

    public async Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await dbContext.Users
            .AsTracking()
            .SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);
    }

    public Task<User?> FindActiveByIdForUpdateAsync(Guid userId, CancellationToken cancellationToken)
    {
        return dbContext.Users
            .FromSql($"""
                SELECT * FROM users
                WHERE id = {userId} AND deactivated_at IS NULL
                FOR NO KEY UPDATE
                """)
            .AsTracking()
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<User?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        return await dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(user => user.Email == normalizedEmail, cancellationToken);
    }

    public void Add(User user)
    {
        dbContext.Users.Add(user);
    }

    public void DiscardPendingAdd(User user)
    {
        var entry = dbContext.Entry(user);
        if (entry.State == EntityState.Added)
            entry.State = EntityState.Detached;
    }

    public void DiscardPendingUpdate(User user)
    {
        var entry = dbContext.Entry(user);
        if (entry.State == EntityState.Modified)
            entry.State = EntityState.Detached;
    }
}
