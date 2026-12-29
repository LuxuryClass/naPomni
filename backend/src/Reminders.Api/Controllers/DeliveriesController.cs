using Microsoft.AspNetCore.Mvc;
using Reminders.Api.Auth;
using Reminders.Api.Infrastructure;
using Reminders.Core.Services;

namespace Reminders.Api.Controllers;

[ApiController]
[Route("teams/{teamId:guid}/deliveries")]
[ProducesResponseType<ApiErrorResponse>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ApiErrorResponse>(StatusCodes.Status500InternalServerError)]
public sealed class DeliveriesController : ControllerBase
{
    private readonly DeliveryService deliveryService;

    public DeliveriesController(DeliveryService deliveryService)
    {
        ArgumentNullException.ThrowIfNull(deliveryService);
        this.deliveryService = deliveryService;
    }

    [HttpPost("{deliveryId:guid}/retry")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Retry(
        Guid teamId, Guid deliveryId, CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        await deliveryService.RetryAsync(userId, teamId, deliveryId, cancellationToken);
        return Accepted();
    }
}
