using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Common;
using SaludConecta.Consent.Application.Notifications;
using SaludConecta.Consent.Interfaces.Assemblers;
using SaludConecta.Consent.Interfaces.Resources;
using SaludConecta.Consent.Interfaces.Security;

namespace SaludConecta.Consent.Interfaces.Controllers;

/// <summary>US012: notification inbox of any authenticated user (the web polls unread-count).</summary>
[ApiController]
[Route("api/v1/notifications")]
[Authorize(Policy = AuthorizationPolicies.AuthenticatedUser)]
[Tags("Consent")]
[Produces("application/json")]
public sealed class NotificationsController : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PageResource<NotificationResource>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResource<NotificationResource>>> ListAsync(
        [FromQuery] bool? unread,
        [FromQuery] int? page,
        [FromQuery] int? size,
        [FromServices] IQueryHandler<ListNotificationsQuery, PageView<NotificationView>> handler,
        CancellationToken cancellationToken)
    {
        var view = await handler.HandleAsync(new ListNotificationsQuery(User.GetNotificationRecipients(), unread, page, size), cancellationToken);
        return Ok(ConsentResourceAssembler.ToResource(view, NotificationResourceAssembler.ToResource));
    }

    [HttpGet("unread-count")]
    [ProducesResponseType<UnreadCountResource>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UnreadCountResource>> UnreadCountAsync(
        [FromServices] IQueryHandler<GetUnreadCountQuery, int> handler,
        CancellationToken cancellationToken) =>
        Ok(new UnreadCountResource(await handler.HandleAsync(new GetUnreadCountQuery(User.GetNotificationRecipients()), cancellationToken)));

    [HttpPost("{notificationId:guid}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> MarkReadAsync(
        Guid notificationId,
        [FromServices] ICommandHandler<MarkNotificationReadCommand, Unit> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new MarkNotificationReadCommand(User.GetNotificationRecipients(), notificationId), cancellationToken);
        return NoContent();
    }
}

/// <summary>US012: FCM devices of the patient (registered after login, removed at logout).</summary>
[ApiController]
[Route("api/v1/me/devices")]
[Authorize(Policy = AuthorizationPolicies.Patient)]
[Tags("Consent")]
public sealed class DevicesController : ControllerBase
{
    [HttpPut("{deviceToken}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RegisterAsync(
        string deviceToken,
        [FromServices] ICommandHandler<RegisterDeviceCommand, Unit> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new RegisterDeviceCommand(User.GetAccountId(), User.GetPatientId(), deviceToken), cancellationToken);
        return NoContent();
    }

    [HttpDelete("{deviceToken}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveAsync(
        string deviceToken,
        [FromServices] ICommandHandler<RemoveDeviceCommand, Unit> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new RemoveDeviceCommand(User.GetAccountId(), deviceToken), cancellationToken);
        return NoContent();
    }
}
