using System.Text.Json.Serialization;
using SaludConecta.Consent.Domain.Notifications;

namespace SaludConecta.Consent.Interfaces.Resources;

public sealed record NotificationLinkResource(string Kind, Guid Id);

/// <summary>OpenAPI Notification (link is omitted when there is nowhere to navigate).</summary>
public sealed record NotificationResource(
    Guid NotificationId,
    NotificationType Type,
    string Title,
    string Message,
    DateTimeOffset CreatedAt,
    bool Read,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] NotificationLinkResource? Link);

/// <summary>OpenAPI UnreadCount.</summary>
public sealed record UnreadCountResource(int Unread);
