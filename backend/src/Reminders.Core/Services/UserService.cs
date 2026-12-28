using Microsoft.EntityFrameworkCore;
using Reminders.Core.Database;
using Reminders.Core.Dtos;
using Reminders.Core.Exceptions;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Security;
using Reminders.Core.Validation;

namespace Reminders.Core.Services;

public class UserService
{
    private readonly IUserRepository userRepository;
    private readonly IUnitOfWork unitOfWork;
    private readonly PasswordHasher passwordHasher;

    public UserService(IUserRepository userRepository, IUnitOfWork unitOfWork, PasswordHasher passwordHasher)
    {
        this.userRepository = userRepository;
        this.unitOfWork = unitOfWork;
        this.passwordHasher = passwordHasher;
    }

    public async Task<UserResponse> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await GetActiveUserAsync(userId, cancellationToken);
        return UserResponse.FromUser(user);
    }

    public async Task<UserResponse> UpdateProfileAsync(
        Guid userId,
        UpdateProfileRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.FirstName?.Any(char.IsControl) == true)
            throw new ValidationException("Имя не должно содержать управляющие символы.");

        if (request.LastName?.Any(char.IsControl) == true)
            throw new ValidationException("Фамилия не должна содержать управляющие символы.");

        var normalizedRequest = new UpdateProfileRequest
        {
            FirstName = request.FirstName?.Trim() ?? string.Empty,
            LastName = string.IsNullOrWhiteSpace(request.LastName) ? null : request.LastName.Trim()
        };
        RequestValidator.Validate(normalizedRequest);

        var user = await GetActiveUserAsync(userId, cancellationToken);
        user.FirstName = normalizedRequest.FirstName;
        user.LastName = normalizedRequest.LastName;
        await SaveUserAsync(user, cancellationToken);
        return UserResponse.FromUser(user);
    }

    public async Task ChangePasswordAsync(
        Guid userId,
        ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        RequestValidator.Validate(request);

        var user = await GetActiveUserAsync(userId, cancellationToken);
        if (!passwordHasher.VerifyPassword(user, request.CurrentPassword))
            throw new ValidationException(ErrorCodes.InvalidCurrentPassword, "Неверный текущий пароль.");

        user.PasswordHash = passwordHasher.HashPassword(user, request.NewPassword);
        await SaveUserAsync(user, cancellationToken);
    }

    private async Task<User> GetActiveUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await userRepository.FindByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundException("Пользователь не найден.");

        if (user.DeactivatedAt.HasValue)
            throw new ForbiddenException("Аккаунт деактивирован.");

        return user;
    }

    private async Task SaveUserAsync(User user, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            userRepository.DiscardPendingUpdate(user);
            if (exception is not DbUpdateConcurrencyException conflict
                || conflict.Entries.Count != 1
                || !ReferenceEquals(conflict.Entries[0].Entity, user))
                throw;

            throw new ConflictException(
                ErrorCodes.UserUpdateConflict,
                "Данные аккаунта изменились. Обновите страницу и повторите попытку.",
                exception);
        }
    }
}
