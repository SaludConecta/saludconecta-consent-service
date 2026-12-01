using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Domain.Notifications;

namespace SaludConecta.Consent.Application.Notifications;

/// <summary>A push message (FCM). Title and body carry no clinical data; data holds identifiers for the deep link.</summary>
public sealed record PushMessage(string Title, string Body, IReadOnlyDictionary<string, string> Data);

/// <summary>Push channel. Failures are logged by the adapter and never undo the inbox notification.</summary>
public interface IPushNotificationSender
{
    Task SendAsync(IReadOnlyList<string> deviceTokens, PushMessage message, CancellationToken cancellationToken);
}

/// <summary>Configurable notification rules (AGENTS.md: emergency overuse, 3 uses in 24 h by default).</summary>
public sealed class NotificationSettings
{
    public const string SectionName = "Notifications";

    public int EmergencyOveruseThreshold { get; set; } = 3;

    public int EmergencyOveruseWindowHours { get; set; } = 24;
}

/// <summary>
/// Stores the notifications of one use case and, once they are committed, pushes the patient ones that have a push
/// channel (ACCESS_REQUESTED and EMERGENCY_ACCESS).
/// </summary>
public sealed class NotificationOutlet(
    INotificationRepository notifications,
    IDeviceRegistrationRepository devices,
    IPushNotificationSender push,
    IUnitOfWork unitOfWork)
{
    private static readonly HashSet<NotificationType> PushTypes = [NotificationType.ACCESS_REQUESTED, NotificationType.EMERGENCY_ACCESS];
    private readonly List<Notification> _pending = [];

    public void Add(Notification notification)
    {
        notifications.Add(notification);
        _pending.Add(notification);
    }

    public async Task SaveAndPushAsync(CancellationToken cancellationToken)
    {
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var toPush = _pending.Where(n => n.RecipientKind == RecipientKind.PATIENT && PushTypes.Contains(n.Type)).ToList();
        _pending.Clear();
        foreach (var notification in toPush)
        {
            var tokens = await devices.ListTokensForPatientAsync(notification.RecipientId, cancellationToken);
            if (tokens.Count == 0)
            {
                continue;
            }

            var data = new Dictionary<string, string>
            {
                ["notificationId"] = notification.Id.ToString(),
                ["type"] = notification.Type.ToString(),
            };
            if (notification.LinkKind is not null && notification.LinkId is { } linkId)
            {
                data["linkKind"] = notification.LinkKind;
                data["linkId"] = linkId.ToString();
            }

            await push.SendAsync(tokens, new PushMessage(notification.Title, notification.Message, data), cancellationToken);
        }
    }
}
