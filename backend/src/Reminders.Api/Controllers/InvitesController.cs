using Microsoft.AspNetCore.Mvc;
using Reminders.Api.Auth;
using Reminders.Api.Infrastructure;
using Reminders.Core.Dtos;
using Reminders.Core.Services;

namespace Reminders.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ProducesResponseType<ApiErrorResponse>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
public sealed class InvitesController : ControllerBase
{
    private const string TeamInviteRoute = "teams/{teamId:guid}/invite";

    private readonly TeamService teamService;

    public InvitesController(TeamService teamService)
    {
        this.teamService = teamService;
    }

    [HttpGet(TeamInviteRoute)]
    [ProducesResponseType<TeamInviteResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TeamInviteResponse>> Get(Guid teamId, CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        var invite = await teamService.GetInviteAsync(userId, teamId, cancellationToken);
        return Ok(invite);
    }

    [HttpPost(TeamInviteRoute)]
    [ProducesResponseType<TeamInviteResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TeamInviteResponse>> Create(Guid teamId, CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        var invite = await teamService.CreateInviteAsync(userId, teamId, cancellationToken);
        return CreatedAtAction(nameof(Get), new { teamId }, invite);
    }

    [HttpDelete(TeamInviteRoute)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Revoke(Guid teamId, CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        await teamService.RevokeInviteAsync(userId, teamId, cancellationToken);
        return NoContent();
    }

    [HttpPost("invites/preview")]
    [ProducesResponseType<TeamInvitePreviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TeamInvitePreviewResponse>> Preview(
        TeamInviteTokenRequest request,
        CancellationToken cancellationToken)
    {
        var preview = await teamService.GetInvitePreviewAsync(request.Token, cancellationToken);
        return Ok(preview);
    }

    [HttpPost("teams/{teamId:guid}/join")]
    [ProducesResponseType<TeamResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<TeamResponse>> Join(
        Guid teamId,
        TeamInviteTokenRequest request,
        CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        var team = await teamService.JoinAsync(userId, teamId, request.Token, cancellationToken);
        return Ok(team);
    }
}
