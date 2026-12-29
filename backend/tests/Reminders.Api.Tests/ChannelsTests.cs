using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Reminders.Api.Tests.Infrastructure;
using Reminders.Core.Dtos;
using Reminders.Core.Services;
using Reminders.Core.Utils;

namespace Reminders.Api.Tests;

public sealed class ChannelsTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory factory;

    public ChannelsTests(ApiFactory factory)
    {
        this.factory = factory;
    }

    [Fact]
    public async Task CreateBinding_ReturnsLinkAndLocationOfPendingBinding()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var (teamId, adminId) = await CreateTeamAsync(cancellationToken);
        using var client = await factory.CreateAuthenticatedClientAsync(adminId, cancellationToken);

        using var createResponse = await client.PostAsync(
            $"/api/teams/{teamId}/channels/bindings", content: null, cancellationToken);

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        Assert.True(createResponse.Headers.CacheControl?.NoStore == true);
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var bindingId = created.GetProperty("bindingId").GetGuid();
        Assert.NotEqual(Guid.Empty, bindingId);
        Assert.True(Uri.TryCreate(created.GetProperty("link").GetString(), UriKind.Absolute, out var link));
        Assert.Equal(Uri.UriSchemeHttps, link.Scheme);
        var location = Assert.IsType<Uri>(createResponse.Headers.Location, exactMatch: false);

        using var statusResponse = await client.GetAsync(location, cancellationToken);

        Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);
        var status = await statusResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Equal(bindingId, status.GetProperty("bindingId").GetGuid());
        Assert.Equal(nameof(ChannelBindingStatus.Pending), status.GetProperty("status").GetString());
        Assert.False(status.TryGetProperty("link", out _));
    }

    [Fact]
    public async Task GetCurrentBindingStatus_WithoutBindings_ReturnsNoContent()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var (teamId, adminId) = await CreateTeamAsync(cancellationToken);
        using var client = await factory.CreateAuthenticatedClientAsync(adminId, cancellationToken);

        using var response = await client.GetAsync(
            $"/api/teams/{teamId}/channels/bindings/current", cancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task CancelBinding_UpdatesBindingStatus()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var (teamId, adminId) = await CreateTeamAsync(cancellationToken);
        using var client = await factory.CreateAuthenticatedClientAsync(adminId, cancellationToken);
        await using var scope = factory.Services.CreateAsyncScope();
        var channelService = scope.ServiceProvider.GetRequiredService<ChannelService>();
        var binding = await channelService.CreateBindingAsync(adminId, teamId, cancellationToken);
        var path = $"/api/teams/{teamId}/channels/bindings/{binding.BindingId}";

        using var cancelResponse = await client.DeleteAsync(path, cancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, cancelResponse.StatusCode);

        using var statusResponse = await client.GetAsync(path, cancellationToken);

        Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);
        var status = await statusResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Equal(nameof(ChannelBindingStatus.Cancelled), status.GetProperty("status").GetString());
    }

    [Fact]
    public async Task CreateBinding_WithoutUser_ReturnsUnauthorized()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var (teamId, _) = await CreateTeamAsync(cancellationToken);
        using var client = factory.CreateClient();

        using var response = await client.PostAsync(
            $"/api/teams/{teamId}/channels/bindings", content: null, cancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task List_AsTeamMember_ReturnsEmptyListWhenNoChatIsConnected()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var (teamId, adminId) = await CreateTeamAsync(cancellationToken);
        await using var scope = factory.Services.CreateAsyncScope();
        var authService = scope.ServiceProvider.GetRequiredService<AuthService>();
        var teamService = scope.ServiceProvider.GetRequiredService<TeamService>();
        var user = await RegisterUserAsync(authService, cancellationToken);
        var invite = await teamService.CreateInviteAsync(adminId, teamId, cancellationToken);
        var token = Assert.IsType<string>(invite.Token);
        var membership = await teamService.JoinAsync(user.Id, teamId, token, cancellationToken);
        Assert.Equal(MemberRole.Member, membership.Role);
        using var client = await factory.CreateAuthenticatedClientAsync(user.Id, cancellationToken);

        using var response = await client.GetAsync($"/api/teams/{teamId}/channels", cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var channels = await response.Content.ReadFromJsonAsync<ChannelTargetResponse[]>(cancellationToken);
        Assert.Empty(Assert.IsType<ChannelTargetResponse[]>(channels));
    }

    private async Task<(Guid TeamId, Guid AdminId)> CreateTeamAsync(CancellationToken cancellationToken)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var authService = scope.ServiceProvider.GetRequiredService<AuthService>();
        var teamService = scope.ServiceProvider.GetRequiredService<TeamService>();
        var admin = await RegisterUserAsync(authService, cancellationToken);
        var team = await teamService.CreateAsync(admin.Id, new TeamCreateRequest
        {
            Name = "Тестовая команда Telegram"
        }, cancellationToken);

        return (team.TeamId, admin.Id);
    }

    private static Task<UserResponse> RegisterUserAsync(AuthService authService, CancellationToken cancellationToken)
    {
        return authService.RegisterAsync(new RegisterRequest
        {
            Email = $"channel-user-{Guid.NewGuid():N}@example.test",
            Password = "test-password-123"
        }, cancellationToken);
    }
}
