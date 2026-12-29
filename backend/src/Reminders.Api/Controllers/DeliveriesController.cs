using Microsoft.AspNetCore.Mvc;
using Reminders.Api.Auth;
using Reminders.Core.Services;

namespace Reminders.Api.Controllers;

[ApiController]
[Route("teams/{teamId:guid}/deliveries")]
public sealed class DeliveriesController : ControllerBase
{
    private readonly DeliveryService deliveryService;

    public DeliveriesController(DeliveryService deliveryService)
    {
        ArgumentNullException.ThrowIfNull(deliveryService);
        this.deliveryService = deliveryService;
    }

    [HttpPost("{deliveryId:guid}/retry")]
    public async Task<IActionResult> Retry(
        Guid teamId, Guid deliveryId, CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        await deliveryService.RetryAsync(userId, teamId, deliveryId, cancellationToken);
        return Accepted();
    }
}
