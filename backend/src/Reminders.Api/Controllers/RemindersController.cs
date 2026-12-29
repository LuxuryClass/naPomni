using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Reminders.Api.Auth;
using Reminders.Api.Infrastructure;
using Reminders.Core.Dtos;
using Reminders.Core.Services;

namespace Reminders.Api.Controllers;

[ApiController]
[Route("teams/{teamId:guid}/reminders")]
[ProducesResponseType<ApiErrorResponse>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ApiErrorResponse>(StatusCodes.Status500InternalServerError)]
public sealed class RemindersController : ControllerBase
{
    private readonly ReminderService reminderService;

    public RemindersController(ReminderService reminderService)
    {
        ArgumentNullException.ThrowIfNull(reminderService);
        this.reminderService = reminderService;
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ReminderResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ReminderResponse>>> List(
        Guid teamId, CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        var reminders = await reminderService.ListAsync(userId, teamId, cancellationToken);
        return Ok(reminders);
    }

    [HttpGet("{reminderId:guid}")]
    [ProducesResponseType<ReminderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReminderResponse>> Get(
        Guid teamId, Guid reminderId, CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        var reminder = await reminderService.GetAsync(userId, teamId, reminderId, cancellationToken);
        return Ok(reminder);
    }

    [HttpPost]
    [ProducesResponseType<ReminderResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<ReminderResponse>> Create(
        Guid teamId, ReminderCreateRequest request, CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        var reminder = await reminderService.CreateAsync(userId, teamId, request, cancellationToken);
        return CreatedAtAction(
            nameof(Get),
            new { teamId, reminderId = reminder.ReminderId },
            reminder
        );
    }

    [HttpPut("{reminderId:guid}")]
    [ProducesResponseType<ReminderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<ReminderResponse>> Update(
        Guid teamId, 
        Guid reminderId, 
        ReminderUpdateRequest request,
        CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        var reminder = await reminderService.UpdateAsync(
            userId, teamId, reminderId, request, cancellationToken);
        return Ok(reminder);
    }

    [HttpDelete("{reminderId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(
        Guid teamId, Guid reminderId, CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        await reminderService.DeleteAsync(userId, teamId, reminderId, cancellationToken);
        return NoContent();
    }

    [HttpPost("{reminderId:guid}/complete")]
    [ProducesResponseType<ReminderOccurrenceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<ReminderOccurrenceResponse>> Complete(
        Guid teamId, 
        Guid reminderId, 
        ReminderCompletionRequest request,
        CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        var occurrence = await reminderService.CompleteAsync(
            userId, teamId, reminderId, request, cancellationToken);
        return Ok(occurrence);
    }

    [HttpPost("{reminderId:guid}/reopen")]
    [ProducesResponseType<ReminderOccurrenceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<ReminderOccurrenceResponse>> Reopen(
        Guid teamId,
        Guid reminderId,
        ReminderCompletionRequest request,
        CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        var occurrence = await reminderService.ReopenAsync(
            userId, teamId, reminderId, request, cancellationToken);
        return Ok(occurrence);
    }

    [HttpGet("~/api/reminders")]
    [ProducesResponseType<IReadOnlyList<ReminderOccurrenceResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<ReminderOccurrenceResponse>>> ListAll(
        [BindRequired] DateOnly date, CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        var occurrences = await reminderService.ListAllAsync(userId, date, cancellationToken);
        return Ok(occurrences);
    }

    [HttpGet("~/api/reminders/calendar")]
    [ProducesResponseType<IReadOnlyList<ReminderOccurrenceResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ReminderOccurrenceResponse>>> ListCalendar(
        [BindRequired] int year,
        [BindRequired] int month,
        Guid? teamId,
        CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        var occurrences = await reminderService.ListCalendarAsync(
            userId, teamId, year, month, cancellationToken);
        return Ok(occurrences);
    }

    [HttpGet("~/api/reminders/archive")]
    [ProducesResponseType<IReadOnlyList<ReminderOccurrenceResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ReminderOccurrenceResponse>>> ListArchive(
        Guid? teamId, CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        var occurrences = await reminderService.ListArchiveAsync(userId, teamId, cancellationToken);
        return Ok(occurrences);
    }
}
