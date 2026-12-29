using Reminders.Core.Models;

namespace Reminders.Core.Repositories;

public interface IUserRepository
{
    Task<bool> IsActiveAsync(Guid userId, CancellationToken cancellationToken);

    Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken);

    Task<User?> FindActiveByIdForUpdateAsync(Guid userId, CancellationToken cancellationToken);

    Task<User?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken);

    void Add(User user);

    void DiscardPendingAdd(User user);

    void DiscardPendingUpdate(User user);
}
