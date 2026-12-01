using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace SaludConecta.Consent.Infrastructure.Messaging;

/// <summary>An integration event this service consumes and the use case that handles it.</summary>
internal sealed record EventSubscription(
    string EventType,
    Func<IServiceProvider, EventEnvelope, CancellationToken, Task> Handle)
{
    public string RoutingKey => EventNaming.ToRoutingKey(EventType);

    /// <summary>Durable queue "consent-service.&lt;routing-key&gt;"; also the consumer name of the inbox.</summary>
    public string QueueName => EventNaming.ToQueueName(EventType);
}

internal static class EventSubscriptionRegistration
{
    /// <summary>Subscribes a use case to an event; the payload is deserialized into <typeparamref name="TPayload"/>.</summary>
    public static IServiceCollection AddEventSubscription<TPayload>(
        this IServiceCollection services,
        string eventType,
        Func<IServiceProvider, TPayload, EventEnvelope, CancellationToken, Task> handle)
    {
        services.AddSingleton(new EventSubscription(eventType, (provider, envelope, cancellationToken) =>
        {
            var payload = envelope.Payload.Deserialize<TPayload>(OutboxWriter.SerializerOptions)
                          ?? throw new JsonException($"Empty payload in {eventType}.");
            return handle(provider, payload, envelope, cancellationToken);
        }));
        return services;
    }
}
