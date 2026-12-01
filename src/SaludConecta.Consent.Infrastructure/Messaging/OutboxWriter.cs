using System.Text.Json;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.IntegrationEvents;
using SaludConecta.Consent.Infrastructure.Observability;
using SaludConecta.Consent.Infrastructure.Persistence;

namespace SaludConecta.Consent.Infrastructure.Messaging;

/// <summary>Adds the event to the current DbContext, so it is committed together with the state change.</summary>
internal sealed class OutboxWriter(ConsentDbContext dbContext, ICorrelationContext correlationContext, TimeProvider timeProvider)
    : IIntegrationEventOutbox
{
    internal static readonly JsonSerializerOptions SerializerOptions = CreateSerializerOptions();

    public void Enqueue(IIntegrationEvent integrationEvent)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var eventType = integrationEvent.GetType().Name;
        var correlationId = correlationContext.CorrelationId ?? Guid.NewGuid().ToString();
        var envelope = new EventEnvelope(
            Guid.CreateVersion7(),
            eventType,
            integrationEvent.Version,
            timeProvider.GetUtcNow(),
            correlationId,
            EventNaming.Producer,
            JsonSerializer.SerializeToElement(integrationEvent, integrationEvent.GetType(), SerializerOptions));

        dbContext.OutboxMessages.Add(new OutboxMessage
        {
            Id = envelope.EventId,
            EventType = eventType,
            RoutingKey = EventNaming.ToRoutingKey(eventType),
            Content = JsonSerializer.Serialize(envelope, SerializerOptions),
            CorrelationId = correlationId,
            OccurredAt = envelope.OccurredAt,
        });
    }

    private static JsonSerializerOptions CreateSerializerOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        return options;
    }
}
