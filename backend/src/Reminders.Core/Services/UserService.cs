using Microsoft.EntityFrameworkCore;
using Reminders.Core.Database;
using Reminders.Core.Dtos;
using Reminders.Core.Exceptions;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Security;
using Reminders.Core.Utils;
using Reminders.Core.Validation;

namespace Reminders.Core.Services;

public class UserService
{
    private readonly IUserRepository userRepository;
    private readonly ITeamRepository teamRepository;
    private readonly ITransactionalUnitOfWork unitOfWork;
    private readonly PasswordHasher passwordHasher;
    private readonly TimeProvider timeProvider;

    public UserService(
        IUserRepository userRepository,
        ITeamRepository teamRepository,
        ITransactionalUnitOfWork unitOfWork,
        PasswordHasher passwordHasher,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(userRepository);
        ArgumentNullException.ThrowIfNull(teamRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(passwordHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        this.userRepository = userRepository;
        this.teamRepository = teamRepository;
        this.unitOfWork = unitOfWork;
        this.passwordHasher = passwordHasher;
        this.timeProvider = timeProvider;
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

    public async Task<DeactivationPreviewResponse> GetDeactivationPreviewAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        await GetActiveUserAsync(userId, cancellationToken);
        return await BuildDeactivationPreviewAsync(userId, cancellationToken);
    }

    public async Task DeactivateAsync(
        Guid userId,
        DeactivateAccountRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        RequestValidator.Validate(request);

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var user = await userRepository.FindActiveByIdForUpdateAsync(userId, cancellationToken)
            ?? throw new ForbiddenException("Аккаунт недоступен.");
        await teamRepository.LockUserTeamsAsync(userId, cancellationToken);

        var preview = await BuildDeactivationPreviewAsync(userId, cancellationToken);
        if (!preview.CanDeactivate)
        {
            throw new ConflictException(
                ErrorCodes.DeactivationBlocked,
                "Вы остались единственным активным участником команды. Пригласите участника или удалите команду.");
        }

        if (request.AdministratorTransfers.Count != preview.AdministratorTransfers.Count
            || preview.AdministratorTransfers.Any(transfer =>
                !request.AdministratorTransfers.TryGetValue(transfer.TeamId, out var successorId)
                || successorId != transfer.NewAdministrator.Id))
        {
            throw new ConflictException(
                ErrorCodes.DeactivationPreviewChanged,
                "Изменился список будущих администраторов. Проверьте его и подтвердите деактивацию ещё раз.");
        }

        foreach (var transfer in preview.AdministratorTransfers)
        {
            await teamRepository.SetMemberRoleAsync(
                transfer.TeamId, transfer.NewAdministrator.Id, MemberRole.Admin, cancellationToken);
        }

        await teamRepository.RemoveMembershipsAsync(userId, cancellationToken);
        user.DeactivatedAt = timeProvider.GetUtcNow().UtcDateTime;
        await SaveUserAsync(user, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<DeactivationPreviewResponse> BuildDeactivationPreviewAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var teams = await teamRepository.ListForDeactivationAsync(userId, cancellationToken);
        var blockedTeams = new List<BlockedTeamResponse>();
        var transfers = new List<AdministratorTransferResponse>();

        foreach (var team in teams)
        {
            if (team.HasOtherActiveAdministrator)
                continue;

            if (team.EarliestOtherActiveMember is null)
            {
                blockedTeams.Add(new BlockedTeamResponse { TeamId = team.TeamId, TeamName = team.TeamName });
                continue;
            }

            if (team.Role == MemberRole.Admin)
            {
                transfers.Add(new AdministratorTransferResponse
                {
                    TeamId = team.TeamId,
                    TeamName = team.TeamName,
                    NewAdministrator = UserResponse.FromUser(team.EarliestOtherActiveMember)
                });
            }
        }

        return new DeactivationPreviewResponse
        {
            BlockedTeams = blockedTeams,
            AdministratorTransfers = transfers
        };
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
