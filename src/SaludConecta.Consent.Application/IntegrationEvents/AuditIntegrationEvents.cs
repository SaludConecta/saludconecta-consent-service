namespace SaludConecta.Consent.Application.IntegrationEvents;

/// <summary>events/events.md: AccessRecordedEvent.</summary>
public sealed record AccessRecordedEvent(Guid RecordId, Guid PatientId, Guid ActorId, string Category, string LegalBasis) : IIntegrationEvent;

/// <summary>Consumed from IAM (events/events.md): payload of ProfessionalDeactivatedEvent.</summary>
public sealed record ProfessionalDeactivatedPayload(Guid AccountId, Guid EstablishmentId, DateTimeOffset DeactivatedAt);

/// <summary>Consumed from Alerts (events/events.md): payload of AlertGeneratedEvent.</summary>
public sealed record AlertGeneratedPayload(Guid AlertId, Guid PatientId, string? RuleId, int? RuleVersion, string? Priority);
