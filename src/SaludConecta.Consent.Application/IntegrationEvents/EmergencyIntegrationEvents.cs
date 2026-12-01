namespace SaludConecta.Consent.Application.IntegrationEvents;

/// <summary>events/events.md: EmergencyAccessGrantedEvent (consumed by notifications and integration).</summary>
public sealed record EmergencyAccessGrantedEvent(
    Guid EmergencyAccessId,
    Guid PatientId,
    Guid ProfessionalId,
    Guid EstablishmentId,
    DateTimeOffset EndsAt,
    IReadOnlyList<string> Scope) : IIntegrationEvent;
