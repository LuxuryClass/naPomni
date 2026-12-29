using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Reminders.Core.Dtos;
using Reminders.Core.Services;

namespace Reminders.Api.Controllers;

[ApiController]
[Route("teams/{teamId:guid}/reminders")]
public sealed class RemindersController : ControllerBase
{
    private readonly ReminderService reminderService;

    public RemindersController(ReminderService reminderService)
    {
        ArgumentNullException.ThrowIfNull(reminderService);
        this.reminderService = reminderService;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ReminderResponse>>> List(
        Guid teamId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var reminders = await reminderService.ListAsync(userId, teamId, cancellationToken);
        return Ok(reminders);
    }

    [HttpGet("{reminderId:guid}")]
    public async Task<ActionResult<ReminderResponse>> Get(
        Guid teamId, Guid reminderId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var reminder = await reminderService.GetAsync(userId, teamId, reminderId, cancellationToken);
        return Ok(reminder);
    }

    [HttpPost]
    public async Task<ActionResult<ReminderResponse>> Create(
        Guid teamId, ReminderCreateRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var reminder = await reminderService.CreateAsync(userId, teamId, request, cancellationToken);
        return CreatedAtAction(
            nameof(Get),
            new { teamId, reminderId = reminder.ReminderId },
            reminder
        );
    }

    [HttpPut("{reminderId:guid}")]
    public async Task<ActionResult<ReminderResponse>> Update(
        Guid teamId, 
        Guid reminderId, 
        ReminderUpdateRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var reminder = await reminderService.UpdateAsync(
            userId, teamId, reminderId, request, cancellationToken);
        return Ok(reminder);
    }

    [HttpDelete("{reminderId:guid}")]
    public async Task<IActionResult> Delete(
        Guid teamId, Guid reminderId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        await reminderService.DeleteAsync(userId, teamId, reminderId, cancellationToken);
        return NoContent();
    }

    [HttpPost("{reminderId:guid}/complete")]
    public async Task<ActionResult<ReminderOccurrenceResponse>> Complete(
        Guid teamId, 
        Guid reminderId, 
        ReminderCompletionRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var occurrence = await reminderService.CompleteAsync(
            userId, teamId, reminderId, request, cancellationToken);
        return Ok(occurrence);
    }

    [HttpPost("{reminderId:guid}/reopen")]
    public async Task<ActionResult<ReminderOccurrenceResponse>> Reopen(
        Guid teamId,
        Guid reminderId,
        ReminderCompletionRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var occurrence = await reminderService.ReopenAsync(
            userId, teamId, reminderId, request, cancellationToken);
        return Ok(occurrence);
    }

    [HttpGet("~/reminders")]
    public async Task<ActionResult<IReadOnlyList<ReminderOccurrenceResponse>>> ListAll(
        [BindRequired] DateOnly date, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var occurrences = await reminderService.ListAllAsync(userId, date, cancellationToken);
        return Ok(occurrences);
    }

    [HttpGet("~/reminders/calendar")]
    public async Task<ActionResult<IReadOnlyList<ReminderOccurrenceResponse>>> ListCalendar(
        [BindRequired] int year,
        [BindRequired] int month,
        Guid? teamId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var occurrences = await reminderService.ListCalendarAsync(
            userId, teamId, year, month, cancellationToken);
        return Ok(occurrences);
    }

    [HttpGet("~/reminders/archive")]
    public async Task<ActionResult<IReadOnlyList<ReminderOccurrenceResponse>>> ListArchive(
        Guid? teamId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var occurrences = await reminderService.ListArchiveAsync(userId, teamId, cancellationToken);
        return Ok(occurrences);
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
