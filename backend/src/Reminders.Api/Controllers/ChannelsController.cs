using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Reminders.Core.Dtos;
using Reminders.Core.Services;

namespace Reminders.Api.Controllers;

[ApiController]
[Route("teams/{teamId:guid}/channels")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ChannelsController : ControllerBase
{
    private readonly ChannelService channelService;

    public ChannelsController(ChannelService channelService)
    {
        ArgumentNullException.ThrowIfNull(channelService);
        this.channelService = channelService;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ChannelTargetResponse>>> List(
        Guid teamId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var channels = await channelService.ListAsync(userId, teamId, cancellationToken);
        return Ok(channels);
    }

    [HttpPost("bindings")]
    public async Task<ActionResult<ChannelBindingResponse>> CreateBinding(
        Guid teamId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var binding = await channelService.CreateBindingAsync(userId, teamId, cancellationToken);
        return CreatedAtAction(
            nameof(GetBindingStatus),
            new { teamId, bindingId = binding.BindingId },
            binding
        );
    }

    [HttpPost("{targetId:guid}/replacement")]
    public async Task<ActionResult<ChannelBindingResponse>> CreateReplacement(
        Guid teamId, Guid targetId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var binding = await channelService.CreateReplacementAsync(
            userId, teamId, targetId, cancellationToken);

        return CreatedAtAction(
            nameof(GetBindingStatus),
            new { teamId, bindingId = binding.BindingId },
            binding
        );
    }

    [HttpPost("{targetId:guid}/reconnection")]
    public async Task<ActionResult<ChannelBindingResponse>> CreateReconnection(
        Guid teamId, Guid targetId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var binding = await channelService.CreateReconnectionAsync(
            userId, teamId, targetId, cancellationToken);

        return CreatedAtAction(
            nameof(GetBindingStatus),
            new { teamId, bindingId = binding.BindingId },
            binding
        );
    }

    [HttpGet("bindings/current")]
    public async Task<ActionResult<ChannelBindingStatusResponse>> GetCurrentBindingStatus(
        Guid teamId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var status = await channelService.GetBindingStatusAsync(
            userId, teamId, bindingId: null, cancellationToken);

        if (status is null)
            return NoContent();

        return Ok(status);
    }

    [HttpGet("bindings/{bindingId:guid}")]
    public async Task<ActionResult<ChannelBindingStatusResponse>> GetBindingStatus(
        Guid teamId, Guid bindingId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var status = await channelService.GetBindingStatusAsync(
            userId, teamId, bindingId, cancellationToken);

        return Ok(status);
    }

    [HttpDelete("bindings/{bindingId:guid}")]
    public async Task<IActionResult> CancelBinding(
        Guid teamId, Guid bindingId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        await channelService.CancelBindingAsync(userId, teamId, bindingId, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{targetId:guid}")]
    public async Task<IActionResult> Remove(
        Guid teamId, Guid targetId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        await channelService.RemoveAsync(userId, teamId, targetId, cancellationToken);
        return NoContent();
    }

    // Временная мера
    private bool TryGetUserId(out Guid userId)
    {
        userId = default;

        return User.Identity?.IsAuthenticated == true
            && Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId)
            && userId != Guid.Empty;
    }
}