using System.Collections.Concurrent;
using SaludConecta.Consent.Application.Notifications;

namespace SaludConecta.Consent.IntegrationTests.Infrastructure;

/// <summary>Stands in for FCM: records every push the service would send.</summary>
public sealed class PushCapture : IPushNotificationSender
{
    private readonly ConcurrentQueue<(IReadOnlyList<string> Tokens, PushMessage Message)> _sent = new();

    public IEnumerable<(IReadOnlyList<string> Tokens, PushMessage Message)> Sent => _sent;

    public Task SendAsync(IReadOnlyList<string> deviceTokens, PushMessage message, CancellationToken cancellationToken)
    {
        _sent.Enqueue((deviceTokens, message));
        return Task.CompletedTask;
    }
}
