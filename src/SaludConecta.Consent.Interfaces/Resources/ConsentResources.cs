using SaludConecta.Consent.Domain.AccessRequests;
using SaludConecta.Consent.Domain.Consents;
using SaludConecta.Consent.Domain.Shared;

namespace SaludConecta.Consent.Interfaces.Resources;

/// <summary>OpenAPI CreateAccessRequest. Fields are optional here so that every missing one gets a Spanish message.</summary>
public sealed record CreateAccessRequestResource(
    Guid? PatientId,
    string? Purpose,
    IReadOnlyList<string>? Scope,
    int? ValidityHours,
    string? Justification);

public sealed record AccessRequestResource(
    Guid RequestId,
    PersonSummaryResource Patient,
    PersonSummaryResource Professional,
    Purpose Purpose,
    IReadOnlyList<ClinicalCategory> Scope,
    int ValidityHours,
    string Justification,
    AccessRequestStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? DecidedAt,
    Guid? ConsentId);

/// <summary>OpenAPI GrantRequest: the patient may reduce scope and validity.</summary>
public sealed record GrantRequestResource(IReadOnlyList<string>? Scope, int? ValidityHours);

public sealed record ConsentResource(
    Guid ConsentId,
    Guid RequestId,
    PersonSummaryResource Professional,
    Purpose Purpose,
    IReadOnlyList<ClinicalCategory> Scope,
    DateTimeOffset ValidFrom,
    DateTimeOffset ValidUntil,
    ConsentStatus Status,
    DateTimeOffset? RevokedAt);

public sealed record ConsentEventResource(
    Guid EventId,
    ConsentEventType Type,
    DateTimeOffset OccurredAt,
    PersonSummaryResource Actor,
    IReadOnlyList<ClinicalCategory>? Scope,
    DateTimeOffset? ValidUntil);
