using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Logging;
using SaludConecta.Consent.Application.Notifications;

namespace SaludConecta.Consent.Infrastructure.Notifications;

public sealed class FirebaseOptions
{
    public const string SectionName = "Firebase";

    /// <summary>Service account JSON for the Admin SDK. Empty: push disabled, inbox only.</summary>
    public string CredentialsPath { get; set; } = string.Empty;
}

/// <summary>Used when Firebase__CredentialsPath is empty: notifications stay in the inbox only.</summary>
internal sealed class DisabledPushNotificationSender(ILogger<DisabledPushNotificationSender> logger) : IPushNotificationSender
{
    public Task SendAsync(IReadOnlyList<string> deviceTokens, PushMessage message, CancellationToken cancellationToken)
    {
        logger.LogDebug("Push disabled; skipping {Count} devices", deviceTokens.Count);
        return Task.CompletedTask;
    }
}

/// <summary>Firebase Cloud Messaging (Admin SDK). A failed push is logged and never fails the notification.</summary>
internal sealed class FirebasePushNotificationSender : IPushNotificationSender
{
    private readonly FirebaseMessaging _messaging;
    private readonly ILogger<FirebasePushNotificationSender> _logger;

    public FirebasePushNotificationSender(FirebaseOptions options, ILogger<FirebasePushNotificationSender> logger)
    {
        _logger = logger;
        var credential = CredentialFactory.FromFile<ServiceAccountCredential>(options.CredentialsPath).ToGoogleCredential();
        var app = FirebaseApp.GetInstance(nameof(FirebasePushNotificationSender))
                  ?? FirebaseApp.Create(new AppOptions { Credential = credential }, nameof(FirebasePushNotificationSender));
        _messaging = FirebaseMessaging.GetMessaging(app);
    }

    public async Task SendAsync(IReadOnlyList<string> deviceTokens, PushMessage message, CancellationToken cancellationToken)
    {
        try
        {
            // The contract (PUT /me/devices/{deviceToken}) registers FCM registration tokens, which the SDK now marks
            // as deprecated in favour of installation IDs (Fids). Switching needs a contract change for the mobile app.
#pragma warning disable CS0618
            var multicast = new MulticastMessage
            {
                Tokens = deviceTokens.ToList(),
                Notification = new Notification { Title = message.Title, Body = message.Body },
                Data = message.Data,
            };
#pragma warning restore CS0618
            var response = await _messaging.SendEachForMulticastAsync(multicast, cancellationToken);
            if (response.FailureCount > 0)
            {
                _logger.LogWarning("Push delivered to {Success} of {Total} devices", response.SuccessCount, deviceTokens.Count);
            }
        }
        catch (Exception exception) when (exception is FirebaseException or HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning("Push could not be sent: {Error}", exception.GetType().Name);
        }
    }
}
