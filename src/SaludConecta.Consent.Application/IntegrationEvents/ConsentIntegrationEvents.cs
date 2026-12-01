namespace SaludConecta.Consent.Application.IntegrationEvents;

// Payloads of events/events.md (section "Consent & Traceability"): identifiers and metadata only.

public sealed record AccessRequestedEvent(Guid RequestId, Guid PatientId, Guid ProfessionalId, Guid EstablishmentId, string Purpose)
    : IIntegrationEvent;

public sealed record ConsentGrantedEvent(
    Guid ConsentId,
    Guid RequestId,
    Guid PatientId,
    Guid ProfessionalId,
    IReadOnlyList<string> Scope,
    DateTimeOffset ValidUntil) : IIntegrationEvent;

public sealed record ConsentDeniedEvent(Guid RequestId, Guid PatientId, Guid ProfessionalId) : IIntegrationEvent;

public sealed record ConsentRevokedEvent(Guid ConsentId, Guid PatientId, Guid ProfessionalId, DateTimeOffset RevokedAt) : IIntegrationEvent;

public sealed record ConsentExpiredEvent(Guid ConsentId, Guid PatientId, Guid ProfessionalId) : IIntegrationEvent;
