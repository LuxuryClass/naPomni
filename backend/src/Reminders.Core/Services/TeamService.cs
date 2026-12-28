using System.Security.Cryptography;
using Npgsql;
using Reminders.Core.Database;
using Reminders.Core.Dtos;
using Reminders.Core.Exceptions;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Security;
using Reminders.Core.Utils;
using Reminders.Core.Validation;

namespace Reminders.Core.Services;

public sealed class TeamService
{
    private const int InviteLifetimeDays = 7;
    private const string DeliveryTargetForeignKey = "fk_deliveries_channel_targets_team_id_target_id";
    private const string TeamNotFoundMessage = "Команда не найдена.";
    private const string InvalidInviteMessage = "Ссылка-приглашение недействительна или срок её действия истёк.";

    private readonly ITeamRepository teamRepository;
    private readonly IUserRepository userRepository;
    private readonly TeamAccess teamAccess;
    private readonly ITransactionalUnitOfWork unitOfWork;
    private readonly TimeProvider timeProvider;
    private readonly SecretProtector? secretProtector;

    public TeamService(
        ITeamRepository teamRepository,
        IUserRepository userRepository,
        TeamAccess teamAccess,
        ITransactionalUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        SecretProtector? secretProtector = null)
    {
        ArgumentNullException.ThrowIfNull(teamRepository);
        ArgumentNullException.ThrowIfNull(userRepository);
        ArgumentNullException.ThrowIfNull(teamAccess);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(timeProvider);

        this.teamRepository = teamRepository;
        this.userRepository = userRepository;
        this.teamAccess = teamAccess;
        this.unitOfWork = unitOfWork;
        this.timeProvider = timeProvider;
        this.secretProtector = secretProtector;
    }

    public async Task<TeamResponse> CreateAsync(Guid userId, TeamCreateRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var team = new Team
        {
            Id = Guid.NewGuid(),
            CreatedAt = utcNow
        };
        ApplySettings(team, request);

        var administrator = new TeamMember
        {
            TeamId = team.Id,
            UserId = userId,
            Role = MemberRole.Admin,
            JoinedAt = utcNow
        };

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await RequireActiveUserForUpdateAsync(userId, cancellationToken);
        teamRepository.Add(team);
        teamRepository.AddMember(administrator);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ToResponse(team, administrator.Role);
    }

    public async Task<TeamResponse> UpdateAsync(
        Guid userId,
        Guid teamId,
        TeamUpdateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var team = await LockTeamAsync(teamId, cancellationToken);
        await teamAccess.RequireAdministratorAsync(userId, teamId, cancellationToken);

        ApplySettings(team, request);
        await teamRepository.UpdateSettingsAsync(team, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ToResponse(team, MemberRole.Admin);
    }

    public async Task<IReadOnlyList<TeamResponse>> ListAsync(Guid userId, CancellationToken cancellationToken)
    {
        var memberships = await teamRepository.ListMembershipsByUserIdAsync(userId, cancellationToken);
        return memberships.Select(member => ToResponse(member.Team, member.Role)).ToArray();
    }

    public async Task<TeamResponse> GetAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        var member = await teamAccess.RequireMembershipAsync(userId, teamId, cancellationToken);
        var team = await teamRepository.FindByIdAsync(teamId, cancellationToken)
            ?? throw new NotFoundException(TeamNotFoundMessage);

        return ToResponse(team, member.Role);
    }

    public async Task<IReadOnlyList<TeamMemberResponse>> ListMembersAsync(
        Guid userId,
        Guid teamId,
        CancellationToken cancellationToken)
    {
        await teamAccess.RequireMembershipAsync(userId, teamId, cancellationToken);

        var members = await teamRepository.ListMembersAsync(teamId, cancellationToken);
        return members.Select(member => new TeamMemberResponse
        {
            UserId = member.UserId,
            Email = member.User.Email,
            FirstName = member.User.FirstName,
            LastName = member.User.LastName,
            Role = member.Role
        }).ToArray();
    }

    public async Task<TeamInviteResponse> CreateInviteAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await LockTeamAsync(teamId, cancellationToken);
        await teamAccess.RequireAdministratorAsync(userId, teamId, cancellationToken);

        var token = SecretTokens.Generate();
        var protectedToken = RequireProtector().Protect(teamId, token);
        var expiresAt = timeProvider.GetUtcNow().UtcDateTime.AddDays(InviteLifetimeDays);
        await teamRepository.SetInviteAsync(
            teamId,
            SecretTokens.Hash(token),
            protectedToken,
            expiresAt,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new TeamInviteResponse { TeamId = teamId, Token = token, ExpiresAt = expiresAt };
    }

    public async Task<TeamInviteResponse> GetInviteAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var team = await LockTeamAsync(teamId, cancellationToken);
        await teamAccess.RequireAdministratorAsync(userId, teamId, cancellationToken);

        if (team.InviteExpiresAt is not DateTime expiresAt
            || expiresAt <= timeProvider.GetUtcNow().UtcDateTime)
            throw new NotFoundException("У команды нет действующего приглашения.");

        if (string.IsNullOrWhiteSpace(team.ProtectedInviteToken))
            throw InviteTokenUnavailable();

        string token;
        try
        {
            token = RequireProtector().Unprotect(teamId, team.ProtectedInviteToken);
        }
        catch (CryptographicException exception)
        {
            throw InviteTokenUnavailable(exception);
        }

        if (!string.Equals(SecretTokens.Hash(token), team.InviteTokenHash, StringComparison.Ordinal))
            throw InviteTokenUnavailable();

        await transaction.CommitAsync(cancellationToken);
        return new TeamInviteResponse { TeamId = teamId, Token = token, ExpiresAt = expiresAt };
    }

    public async Task<TeamInvitePreviewResponse> GetInvitePreviewAsync(
        string inviteToken,
        CancellationToken cancellationToken)
    {
        var tokenHash = GetInviteHash(inviteToken);
        var team = await teamRepository.FindByInviteHashAsync(tokenHash, cancellationToken)
            ?? throw new NotFoundException(InvalidInviteMessage);
        ValidateInvite(team, tokenHash, timeProvider.GetUtcNow().UtcDateTime);

        return new TeamInvitePreviewResponse
        {
            TeamId = team.Id,
            Name = team.Name,
            Color = team.Color,
            Icon = team.Icon
        };
    }

    public async Task RevokeInviteAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await LockTeamAsync(teamId, cancellationToken);
        await teamAccess.RequireAdministratorAsync(userId, teamId, cancellationToken);

        await teamRepository.ClearInviteAsync(teamId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<TeamResponse> JoinAsync(
        Guid userId,
        Guid teamId,
        string inviteToken,
        CancellationToken cancellationToken)
    {
        var tokenHash = GetInviteHash(inviteToken);
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await RequireActiveUserForUpdateAsync(userId, cancellationToken);
        var team = await teamRepository.FindByIdForUpdateAsync(teamId, cancellationToken)
            ?? throw new NotFoundException(InvalidInviteMessage);
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        ValidateInvite(team, tokenHash, utcNow);

        var membership = await teamRepository.FindMemberAsync(teamId, userId, cancellationToken);
        if (membership is null)
        {
            membership = new TeamMember
            {
                TeamId = teamId,
                UserId = userId,
                Role = MemberRole.Member,
                JoinedAt = utcNow
            };
            teamRepository.AddMember(membership);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return ToResponse(team, membership.Role);
    }

    public async Task ChangeMemberRoleAsync(
        Guid userId, Guid teamId, Guid memberUserId, MemberRole role, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(role))
            throw new ValidationException("Указана неизвестная роль в команде.");

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await LockTeamAsync(teamId, cancellationToken);
        await teamAccess.RequireAdministratorAsync(userId, teamId, cancellationToken);

        var member = await FindMemberAsync(teamId, memberUserId, cancellationToken);
        if (role != MemberRole.Admin)
            await EnsureAdministratorRemainsAsync(member, cancellationToken);

        await teamRepository.SetMemberRoleAsync(teamId, memberUserId, role, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public Task LeaveAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        return RemoveMemberAsync(userId, teamId, userId, cancellationToken);
    }

    public async Task RemoveMemberAsync(Guid userId, Guid teamId, Guid memberUserId, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await LockTeamAsync(teamId, cancellationToken);
        var actor = await teamAccess.RequireMembershipAsync(userId, teamId, cancellationToken);
        if (memberUserId != userId && actor.Role != MemberRole.Admin)
            throw new ForbiddenException("Исключать участников может только администратор команды.");

        var member = memberUserId == userId
            ? actor
            : await FindMemberAsync(teamId, memberUserId, cancellationToken);
        await EnsureAdministratorRemainsAsync(member, cancellationToken);

        await teamRepository.RemoveMemberAsync(teamId, memberUserId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await LockTeamAsync(teamId, cancellationToken);
        await teamAccess.RequireAdministratorAsync(userId, teamId, cancellationToken);

        try
        {
            await teamRepository.DeleteAsync(teamId, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (PostgresException exception)
            when (exception.SqlState is (PostgresErrorCodes.RestrictViolation or PostgresErrorCodes.ForeignKeyViolation)
                && exception.ConstraintName == DeliveryTargetForeignKey)
        {
            throw new ConflictException(
                ErrorCodes.TeamHasDeliveries,
                "Команду нельзя удалить, пока в ней есть записи об отправках.",
                exception);
        }
    }

    private static string GetInviteHash(string inviteToken)
    {
        if (string.IsNullOrWhiteSpace(inviteToken))
            throw new NotFoundException(InvalidInviteMessage);

        return SecretTokens.Hash(inviteToken);
    }

    private static void ValidateInvite(Team team, string tokenHash, DateTime utcNow)
    {
        if (team.InviteExpiresAt is not DateTime expiresAt
            || expiresAt <= utcNow
            || !string.Equals(team.InviteTokenHash, tokenHash, StringComparison.Ordinal))
            throw new NotFoundException(InvalidInviteMessage);
    }

    private SecretProtector RequireProtector()
    {
        return secretProtector
            ?? throw new InvalidOperationException("Для защиты приглашений задайте DataProtection__CertificateBase64.");
    }

    private static ConflictException InviteTokenUnavailable(Exception? exception = null)
    {
        return new ConflictException(
            ErrorCodes.InviteTokenUnavailable,
            "Не удалось восстановить ссылку. Создайте новое приглашение.",
            exception);
    }

    private async Task RequireActiveUserForUpdateAsync(Guid userId, CancellationToken cancellationToken)
    {
        _ = await userRepository.FindActiveByIdForUpdateAsync(userId, cancellationToken)
            ?? throw new ForbiddenException("Аккаунт недоступен.");
    }

    private async Task<Team> LockTeamAsync(Guid teamId, CancellationToken cancellationToken)
    {
        return await teamRepository.FindByIdForUpdateAsync(teamId, cancellationToken)
            ?? throw new NotFoundException(TeamNotFoundMessage);
    }

    private async Task<TeamMember> FindMemberAsync(Guid teamId, Guid userId, CancellationToken cancellationToken)
    {
        return await teamRepository.FindMemberAsync(teamId, userId, cancellationToken)
            ?? throw new NotFoundException("Участник команды не найден.");
    }

    private async Task EnsureAdministratorRemainsAsync(TeamMember member, CancellationToken cancellationToken)
    {
        if (member.Role == MemberRole.Admin
            && !await teamRepository.HasOtherActiveAdministratorAsync(member.TeamId, member.UserId, cancellationToken))
        {
            throw new ConflictException(
                ErrorCodes.TeamLastAdministrator,
                "У команды должен оставаться хотя бы один администратор. Сначала назначьте замену.");
        }
    }

    private static void ApplySettings(Team team, TeamSettingsRequest request)
    {
        RequestValidator.Validate(request);
        if (request.Name.Any(char.IsControl))
            throw new ValidationException("Укажите название команды без управляющих символов.");

        team.Name = request.Name;
        team.Color = request.Color;
        team.Icon = request.Icon;
    }

    private static TeamResponse ToResponse(Team team, MemberRole role)
    {
        return new TeamResponse
        {
            TeamId = team.Id,
            Name = team.Name,
            Color = team.Color,
            Icon = team.Icon,
            Role = role
        };
    }
}
