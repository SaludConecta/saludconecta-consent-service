namespace SaludConecta.Consent.Application.IntegrationEvents;

/// <summary>events/events.md: AccessRecordedEvent.</summary>
public sealed record AccessRecordedEvent(Guid RecordId, Guid PatientId, Guid ActorId, string Category, string LegalBasis) : IIntegrationEvent;

/// <summary>Consumed from IAM (events/events.md): payload of ProfessionalDeactivatedEvent.</summary>
public sealed record ProfessionalDeactivatedPayload(Guid AccountId, Guid EstablishmentId, DateTimeOffset DeactivatedAt);
