using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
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
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        await deliveryService.RetryAsync(userId, teamId, deliveryId, cancellationToken);
        return Accepted();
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
