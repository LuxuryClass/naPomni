using Microsoft.EntityFrameworkCore;
using Reminders.Core.Database;
using Reminders.Core.Models;

namespace Reminders.Core.Repositories;

public class UserRepository(RemindersDbContext dbContext) : IUserRepository
{
    public async Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await dbContext.Users.AsTracking().SingleOrDefaultAsync(
            user => user.Id == userId, cancellationToken);
    }

    public async Task<User?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        return await dbContext.Users.AsTracking().SingleOrDefaultAsync(
            user => user.Email == normalizedEmail, cancellationToken);
    }

    public void Add(User user)
    {
        dbContext.Users.Add(user);
    }
}
