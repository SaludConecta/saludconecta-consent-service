using SaludConecta.Consent.Application.Authorization;
using SaludConecta.Consent.Domain.Audit;
using SaludConecta.Consent.Domain.Shared;

namespace SaludConecta.Consent.Interfaces.Resources;

/// <summary>OpenAPI AuthorizationCheckRequest.</summary>
public sealed record AuthorizationCheckRequestResource(Guid? ActorId, string? Role, Guid? PatientId, string? Category);

/// <summary>OpenAPI AuthorizationCheckResponse.</summary>
public sealed record AuthorizationCheckResponseResource(
    AuthorizationDecision Decision,
    LegalBasis? LegalBasis,
    Guid? ConsentId,
    Guid? EmergencyAccessId,
    IReadOnlyList<ClinicalCategory> AllowedCategories,
    DateTimeOffset? ValidUntil,
    DenialReason? DenialReason);

/// <summary>OpenAPI RecordAccessRequest.</summary>
public sealed record RecordAccessRequestResource(
    Guid? ActorId,
    string? Role,
    Guid? PatientId,
    string? Category,
    string? ResourceDescription,
    IReadOnlyList<string>? ResourceIds,
    string? LegalBasis,
    Guid? ConsentId,
    Guid? EmergencyAccessId);

/// <summary>OpenAPI RecordAccessResponse.</summary>
public sealed record RecordAccessResponseResource(Guid RecordId);

/// <summary>OpenAPI PatientAuthorizationStatus.</summary>
public sealed record PatientAuthorizationStatusResource(PatientAuthorizationStatus Status, DateTimeOffset? ValidUntil);
