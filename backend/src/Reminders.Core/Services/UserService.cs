using Reminders.Core.Dtos;
using Reminders.Core.Exceptions;
using Reminders.Core.Repositories;

namespace Reminders.Core.Services;

public class UserService
{
    private readonly IUserRepository userRepository;

    public UserService(IUserRepository userRepository)
    {
        this.userRepository = userRepository;
    }

    public async Task<UserResponse> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await userRepository.FindByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            throw new NotFoundException("Пользователь не найден.");
        }

        return new UserResponse { Id = user.Id, Email = user.Email };
    }
}
