using Microsoft.AspNetCore.Mvc;
using Reminders.Api.Auth;
using Reminders.Api.Infrastructure;
using Reminders.Core.Dtos;
using Reminders.Core.Services;

namespace Reminders.Api.Controllers;

[ApiController]
[Route("teams")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ProducesResponseType<ApiErrorResponse>(StatusCodes.Status401Unauthorized)]
public sealed class TeamsController : ControllerBase
{
    private readonly TeamService teamService;

    public TeamsController(TeamService teamService)
    {
        this.teamService = teamService;
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TeamResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TeamResponse>>> List(CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        var teams = await teamService.ListAsync(userId, cancellationToken);
        return Ok(teams);
    }

    [HttpGet("{teamId:guid}")]
    [ProducesResponseType<TeamResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<TeamResponse>> Get(Guid teamId, CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        var team = await teamService.GetAsync(userId, teamId, cancellationToken);
        return Ok(team);
    }

    [HttpPost]
    [ProducesResponseType<TeamResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<TeamResponse>> Create(TeamCreateRequest request, CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        var team = await teamService.CreateAsync(userId, request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { teamId = team.TeamId }, team);
    }

    [HttpPut("{teamId:guid}")]
    [ProducesResponseType<TeamResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TeamResponse>> Update(
        Guid teamId,
        TeamUpdateRequest request,
        CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        var team = await teamService.UpdateAsync(userId, teamId, request, cancellationToken);
        return Ok(team);
    }

    [HttpDelete("{teamId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid teamId, CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        await teamService.DeleteAsync(userId, teamId, cancellationToken);
        return NoContent();
    }

    [HttpGet("{teamId:guid}/members")]
    [ProducesResponseType<IReadOnlyList<TeamMemberResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<TeamMemberResponse>>> ListMembers(
        Guid teamId,
        CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        var members = await teamService.ListMembersAsync(userId, teamId, cancellationToken);
        return Ok(members);
    }

    [HttpPut("{teamId:guid}/members/{memberUserId:guid}/role")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ChangeMemberRole(
        Guid teamId,
        Guid memberUserId,
        ChangeMemberRoleRequest request,
        CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        await teamService.ChangeMemberRoleAsync(userId, teamId, memberUserId, request.Role!.Value, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{teamId:guid}/members/{memberUserId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RemoveMember(
        Guid teamId,
        Guid memberUserId,
        CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        await teamService.RemoveMemberAsync(userId, teamId, memberUserId, cancellationToken);
        return NoContent();
    }

    [HttpPost("{teamId:guid}/leave")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Leave(Guid teamId, CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        await teamService.LeaveAsync(userId, teamId, cancellationToken);
        return NoContent();
    }
}
