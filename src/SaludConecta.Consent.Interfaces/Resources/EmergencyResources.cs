using SaludConecta.Consent.Domain.Emergency;
using SaludConecta.Consent.Domain.Shared;

namespace SaludConecta.Consent.Interfaces.Resources;

/// <summary>OpenAPI CreateEmergencyAccess. The password is only forwarded to IAM, never stored nor logged.</summary>
public sealed record CreateEmergencyAccessResource(Guid? PatientId, string? Reason, string? Justification, string? Password);

/// <summary>OpenAPI ReviewEmergencyAccess.</summary>
public sealed record ReviewEmergencyAccessResource(string? Decision, string? Observation);

public sealed record EmergencyAccessResource(
    Guid EmergencyAccessId,
    PersonSummaryResource Patient,
    PersonSummaryResource Professional,
    EmergencyReason Reason,
    string Justification,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    IReadOnlyList<ClinicalCategory> Scope,
    ReviewStatus ReviewStatus,
    PersonSummaryResource? ReviewedBy,
    string? ReviewObservation);
