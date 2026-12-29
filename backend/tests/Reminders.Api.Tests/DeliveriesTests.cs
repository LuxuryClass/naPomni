using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reminders.Api.Tests.Infrastructure;
using Reminders.Core.Database;
using Reminders.Core.Dtos;
using Reminders.Core.Models;
using Reminders.Core.Services;
using Reminders.Core.Utils;

namespace Reminders.Api.Tests;

public sealed class DeliveriesTests : IClassFixture<ApiFactory>
{
    private static long nextChatId = -1_000_000_000_000;

    private readonly ApiFactory factory;

    public DeliveriesTests(ApiFactory factory)
    {
        this.factory = factory;
    }

    [Fact]
    public async Task Retry_AsTeamMember_ReturnsAcceptedAndRequeuesFailedDelivery()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var (delivery, adminId) = await CreateFailedDeliveryAsync(cancellationToken);
        var memberId = await JoinAsMemberAsync(delivery.TeamId, adminId, cancellationToken);
        using var client = await factory.CreateAuthenticatedClientAsync(memberId, cancellationToken);

        using var response = await client.PostAsync(
            $"/api/teams/{delivery.TeamId}/deliveries/{delivery.Id}/retry", content: null, cancellationToken);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var saved = await ReadDeliveryAsync(delivery.Id, cancellationToken);
        Assert.Equal(DeliveryStatus.Pending, saved.Status);
        Assert.Equal(factory.Clock.GetUtcNow().UtcDateTime, saved.NextAttemptAt);
        Assert.Null(saved.LastError);
        Assert.Equal(delivery.Attempts, saved.Attempts);
    }

    [Fact]
    public async Task Retry_WithoutUser_ReturnsUnauthorizedAndKeepsDeliveryFailed()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var (delivery, _) = await CreateFailedDeliveryAsync(cancellationToken);
        using var client = factory.CreateClient();

        using var response = await client.PostAsync(
            $"/api/teams/{delivery.TeamId}/deliveries/{delivery.Id}/retry", content: null, cancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var saved = await ReadDeliveryAsync(delivery.Id, cancellationToken);
        Assert.Equal(DeliveryStatus.Failed, saved.Status);
        Assert.Equal(delivery.NextAttemptAt, saved.NextAttemptAt);
        Assert.Equal(delivery.LastError, saved.LastError);
        Assert.Equal(delivery.Attempts, saved.Attempts);
    }

    private async Task<(Delivery Delivery, Guid AdminId)> CreateFailedDeliveryAsync(
        CancellationToken cancellationToken)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var authService = scope.ServiceProvider.GetRequiredService<AuthService>();
        var teamService = scope.ServiceProvider.GetRequiredService<TeamService>();
        var dbContext = scope.ServiceProvider.GetRequiredService<RemindersDbContext>();
        var admin = await RegisterUserAsync(authService, cancellationToken);
        var team = await teamService.CreateAsync(admin.Id, new TeamCreateRequest
        {
            Name = "Тестовая команда доставок"
        }, cancellationToken);

        var scheduledAt = factory.Clock.GetUtcNow().UtcDateTime.AddHours(-1);
        var target = new ChannelTarget
        {
            Id = Guid.NewGuid(),
            TeamId = team.TeamId,
            Type = ChannelType.Telegram,
            Address = Interlocked.Decrement(ref nextChatId).ToString(CultureInfo.InvariantCulture),
            Title = "Тестовый чат",
            CreatedAt = scheduledAt.AddDays(-1)
        };
        var delivery = new Delivery
        {
            Id = Guid.NewGuid(),
            TeamId = team.TeamId,
            TargetId = target.Id,
            Title = "Подготовить отчёт",
            ScheduledAt = scheduledAt,
            Status = DeliveryStatus.Failed,
            Attempts = 2,
            NextAttemptAt = scheduledAt.AddMinutes(2),
            LastError = "Тестовая ошибка доставки",
            CreatedAt = scheduledAt
        };

        dbContext.ChannelTargets.Add(target);
        dbContext.Deliveries.Add(delivery);
        await dbContext.SaveChangesAsync(cancellationToken);

        return (delivery, admin.Id);
    }

    private async Task<Guid> JoinAsMemberAsync(Guid teamId, Guid adminId, CancellationToken cancellationToken)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var authService = scope.ServiceProvider.GetRequiredService<AuthService>();
        var teamService = scope.ServiceProvider.GetRequiredService<TeamService>();
        var user = await RegisterUserAsync(authService, cancellationToken);
        var invite = await teamService.CreateInviteAsync(adminId, teamId, cancellationToken);
        var token = Assert.IsType<string>(invite.Token);
        var membership = await teamService.JoinAsync(user.Id, teamId, token, cancellationToken);
        Assert.Equal(MemberRole.Member, membership.Role);
        return user.Id;
    }

    private async Task<Delivery> ReadDeliveryAsync(Guid deliveryId, CancellationToken cancellationToken)
    {
        // Новый контекст читает состояние из базы после завершения HTTP-запроса.
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<RemindersDbContext>();
        return await dbContext.Deliveries.AsNoTracking()
            .SingleAsync(delivery => delivery.Id == deliveryId, cancellationToken);
    }

    private static Task<UserResponse> RegisterUserAsync(AuthService authService, CancellationToken cancellationToken)
    {
        return authService.RegisterAsync(new RegisterRequest
        {
            Email = $"delivery-user-{Guid.NewGuid():N}@example.test",
            Password = "test-password-123"
        }, cancellationToken);
    }
}
