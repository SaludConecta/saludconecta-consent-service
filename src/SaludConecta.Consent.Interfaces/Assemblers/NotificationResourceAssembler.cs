using SaludConecta.Consent.Application.Notifications;
using SaludConecta.Consent.Interfaces.Resources;

namespace SaludConecta.Consent.Interfaces.Assemblers;

public static class NotificationResourceAssembler
{
    public static NotificationResource ToResource(NotificationView view) => new(
        view.NotificationId,
        view.Type,
        view.Title,
        view.Message,
        view.CreatedAt,
        view.Read,
        view.Link is { } link ? new NotificationLinkResource(link.Kind, link.Id) : null);
}
