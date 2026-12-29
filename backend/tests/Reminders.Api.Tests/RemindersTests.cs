using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Reminders.Api.Tests.Infrastructure;
using Reminders.Core.Dtos;
using Reminders.Core.Services;

namespace Reminders.Api.Tests;

public sealed class RemindersTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory factory;

    public RemindersTests(ApiFactory factory)
    {
        this.factory = factory;
    }

    [Fact]
    public async Task CreateReminder_ReturnsLocationOfSavedReminder()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scope = factory.Services.CreateAsyncScope();
        var authService = scope.ServiceProvider.GetRequiredService<AuthService>();
        var teamService = scope.ServiceProvider.GetRequiredService<TeamService>();
        var user = await authService.RegisterAsync(new RegisterRequest
        {
            Email = $"reminder-author-{Guid.NewGuid():N}@example.test",
            Password = "test-password-123"
        }, cancellationToken);
        var team = await teamService.CreateAsync(user.Id, new TeamCreateRequest
        {
            Name = "Тестовая команда"
        }, cancellationToken);

        using var client = await factory.CreateAuthenticatedClientAsync(user.Id, cancellationToken);
        var request = new ReminderCreateRequest
        {
            Title = "Подготовить отчёт",
            StartLocal = DateTime.SpecifyKind(factory.Clock.GetUtcNow().UtcDateTime.AddHours(1), DateTimeKind.Unspecified),
            TimeZoneId = "UTC"
        };

        using var createResponse = await client.PostAsJsonAsync(
            $"/api/teams/{team.TeamId}/reminders", request, cancellationToken);

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = Assert.IsType<ReminderResponse>(await createResponse.Content
            .ReadFromJsonAsync<ReminderResponse>(cancellationToken));
        Assert.NotEqual(Guid.Empty, created.ReminderId);
        var location = Assert.IsType<Uri>(createResponse.Headers.Location, exactMatch: false);

        using var getResponse = await client.GetAsync(location, cancellationToken);

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var saved = Assert.IsType<ReminderResponse>(await getResponse.Content
            .ReadFromJsonAsync<ReminderResponse>(cancellationToken));
        Assert.Equal(created.ReminderId, saved.ReminderId);
        Assert.Equal(team.TeamId, saved.TeamId);
        Assert.Equal(user.Id, saved.AuthorId);
        Assert.Equal(request.Title, saved.Title);
        Assert.Equal(request.StartLocal, saved.StartLocal);
    }
}
