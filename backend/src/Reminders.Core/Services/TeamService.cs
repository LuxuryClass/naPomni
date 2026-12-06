using Npgsql;
using Reminders.Core.Database;
using Reminders.Core.Dtos;
using Reminders.Core.Exceptions;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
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
    private readonly ITransactionalUnitOfWork unitOfWork;
    private readonly TimeProvider timeProvider;

    public TeamService(ITeamRepository teamRepository, ITransactionalUnitOfWork unitOfWork, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(teamRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(timeProvider);

        this.teamRepository = teamRepository;
        this.unitOfWork = unitOfWork;
        this.timeProvider = timeProvider;
    }

    public async Task<TeamResponse> CreateAsync(Guid userId, TeamCreateRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Any(char.IsControl))
            throw new ValidationException("Укажите название команды без управляющих символов.");

        if (name.Length > ValidationLimits.TeamNameMaxLength)
            throw new ValidationException($"Название команды должно содержать до {ValidationLimits.TeamNameMaxLength} символов.");

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var team = new Team
        {
            Id = Guid.NewGuid(),
            Name = name,
            CreatedAt = utcNow
        };
        var administrator = new TeamMember
        {
            TeamId = team.Id,
            UserId = userId,
            Role = MemberRole.Admin,
            JoinedAt = utcNow
        };

        teamRepository.Add(team);
        teamRepository.AddMember(administrator);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ToResponse(team, administrator.Role);
    }

    public async Task<IReadOnlyList<TeamResponse>> ListAsync(Guid userId, CancellationToken cancellationToken)
    {
        var memberships = await teamRepository.ListMembershipsByUserIdAsync(userId, cancellationToken);
        return memberships.Select(member => ToResponse(member.Team, member.Role)).ToArray();
    }

    public async Task<TeamResponse> GetAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        var member = await RequireMembershipAsync(userId, teamId, cancellationToken);
        var team = await teamRepository.FindByIdAsync(teamId, cancellationToken)
            ?? throw new NotFoundException(TeamNotFoundMessage);

        return ToResponse(team, member.Role);
    }

    public async Task<IReadOnlyList<TeamMemberResponse>> ListMembersAsync(
        Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        await RequireMembershipAsync(userId, teamId, cancellationToken);

        var members = await teamRepository.ListMembersAsync(teamId, cancellationToken);
        return members.Select(member => new TeamMemberResponse
        {
            UserId = member.UserId,
            Email = member.User.Email,
            Role = member.Role
        }).ToArray();
    }

    public async Task<TeamInviteResponse> CreateInviteAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await LockTeamAsync(teamId, cancellationToken);
        await RequireAdministratorAsync(userId, teamId, cancellationToken);

        var token = SecretTokens.Generate();
        var expiresAt = timeProvider.GetUtcNow().UtcDateTime.AddDays(InviteLifetimeDays);
        await teamRepository.SetInviteAsync(teamId, SecretTokens.Hash(token), expiresAt, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new TeamInviteResponse { TeamId = teamId, Token = token, ExpiresAt = expiresAt };
    }

    public async Task<TeamResponse> JoinAsync(
        Guid userId, Guid teamId, string inviteToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(inviteToken))
            throw new NotFoundException(InvalidInviteMessage);

        var tokenHash = SecretTokens.Hash(inviteToken);
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var team = await teamRepository.FindByIdForUpdateAsync(teamId, cancellationToken);
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        if (team is null
            || team.InviteExpiresAt is not DateTime expiresAt
            || expiresAt <= utcNow
            || !string.Equals(team.InviteTokenHash, tokenHash, StringComparison.Ordinal))
            throw new NotFoundException(InvalidInviteMessage);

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
        await RequireAdministratorAsync(userId, teamId, cancellationToken);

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
        var actor = await RequireMembershipAsync(userId, teamId, cancellationToken);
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
        await RequireAdministratorAsync(userId, teamId, cancellationToken);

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

    private async Task LockTeamAsync(Guid teamId, CancellationToken cancellationToken)
    {
        _ = await teamRepository.FindByIdForUpdateAsync(teamId, cancellationToken)
            ?? throw new NotFoundException(TeamNotFoundMessage);
    }

    private async Task<TeamMember> RequireMembershipAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        return await teamRepository.FindMemberAsync(teamId, userId, cancellationToken)
            ?? throw new ForbiddenException("У вас нет доступа к этой команде.");
    }

    private async Task RequireAdministratorAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        var member = await RequireMembershipAsync(userId, teamId, cancellationToken);
        if (member.Role != MemberRole.Admin)
            throw new ForbiddenException("Это действие доступно только администратору команды.");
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

    private static TeamResponse ToResponse(Team team, MemberRole role)
    {
        return new TeamResponse { TeamId = team.Id, Name = team.Name, Role = role };
    }
}
