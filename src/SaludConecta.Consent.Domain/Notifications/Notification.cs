using SaludConecta.Consent.Domain.Common;

namespace SaludConecta.Consent.Domain.Notifications;

/// <summary>OpenAPI Notification.type.</summary>
public enum NotificationType
{
    ACCESS_REQUESTED,
    CONSENT_GRANTED,
    CONSENT_DENIED,
    CONSENT_REVOKED,
    EMERGENCY_ACCESS,
    EMERGENCY_OVERUSE,
    HIGH_PRIORITY_ALERT,
}

/// <summary>
/// Who receives a notification: one account (professional), one patient (by patientId, so it works for patients
/// who create their account later) or every administrator of an establishment.
/// </summary>
public enum RecipientKind
{
    ACCOUNT,
    PATIENT,
    ESTABLISHMENT_ADMINS,
}

public readonly record struct Recipient(RecipientKind Kind, Guid Id)
{
    public static Recipient Account(Guid accountId) => new(RecipientKind.ACCOUNT, accountId);

    public static Recipient Patient(Guid patientId) => new(RecipientKind.PATIENT, patientId);

    public static Recipient EstablishmentAdmins(Guid establishmentId) => new(RecipientKind.ESTABLISHMENT_ADMINS, establishmentId);
}

/// <summary>Where the client navigates when the notification is opened (deep link).</summary>
public static class NotificationLinkKind
{
    public const string AccessRequest = "ACCESS_REQUEST";
    public const string Consent = "CONSENT";
    public const string EmergencyAccess = "EMERGENCY_ACCESS";
    public const string Alert = "ALERT";
}

/// <summary>An inbox item. Its texts carry names and identifiers only, never clinical data.</summary>
public sealed class Notification
{
    public const int TitleMaxLength = 120;
    public const int MessageMaxLength = 500;

    private Notification()
    {
    }

    public Guid Id { get; private set; }

    public RecipientKind RecipientKind { get; private set; }

    public Guid RecipientId { get; private set; }

    public NotificationType Type { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Message { get; private set; } = string.Empty;

    public string? LinkKind { get; private set; }

    public Guid? LinkId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ReadAt { get; private set; }

    public bool IsRead => ReadAt.HasValue;

    public Recipient Recipient => new(RecipientKind, RecipientId);

    public static Notification Create(
        Recipient recipient,
        NotificationType type,
        string title,
        string message,
        string? linkKind,
        Guid? linkId,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Length > TitleMaxLength)
        {
            throw new DomainValidationException("title", "El título de la notificación no es válido.");
        }

        if (string.IsNullOrWhiteSpace(message) || message.Length > MessageMaxLength)
        {
            throw new DomainValidationException("message", "El mensaje de la notificación no es válido.");
        }

        return new Notification
        {
            Id = Guid.CreateVersion7(),
            RecipientKind = recipient.Kind,
            RecipientId = recipient.Id,
            Type = type,
            Title = title,
            Message = message,
            LinkKind = linkKind,
            LinkId = linkId,
            CreatedAt = Timestamps.Normalize(now),
        };
    }

    /// <summary>Idempotent: the first reading time is kept.</summary>
    public void MarkRead(DateTimeOffset now) => ReadAt ??= Timestamps.Normalize(now);
}

public interface INotificationRepository
{
    void Add(Notification notification);

    Task<Notification?> FindForAsync(Guid notificationId, IReadOnlyCollection<Recipient> recipients, CancellationToken cancellationToken);

    Task<(IReadOnlyList<Notification> Items, int Total)> ListForAsync(
        IReadOnlyCollection<Recipient> recipients,
        bool? unread,
        int skip,
        int take,
        CancellationToken cancellationToken);

    Task<int> CountUnreadAsync(IReadOnlyCollection<Recipient> recipients, CancellationToken cancellationToken);
}
