namespace SaludConecta.Consent.Application.IntegrationEvents;

/// <summary>
/// Event published to other bounded contexts through the outbox.
/// The payload carries only identifiers and metadata (see events/events.md), never clinical data.
/// </summary>
public interface IIntegrationEvent
{
    int Version => 1;
}
