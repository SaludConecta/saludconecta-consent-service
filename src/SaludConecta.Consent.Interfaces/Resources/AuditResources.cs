using SaludConecta.Consent.Application.Integrity;
using SaludConecta.Consent.Domain.Audit;
using SaludConecta.Consent.Domain.Integrity;
using SaludConecta.Consent.Domain.Shared;

namespace SaludConecta.Consent.Interfaces.Resources;

/// <summary>OpenAPI AccessRecord.</summary>
public sealed record AccessRecordResource(
    Guid RecordId,
    DateTimeOffset AccessedAt,
    PersonSummaryResource Actor,
    EstablishmentSummaryResource? Establishment,
    ClinicalCategory Category,
    string ResourceDescription,
    LegalBasis LegalBasis,
    Guid? ConsentId,
    Guid? EmergencyAccessId);

/// <summary>OpenAPI AccessRecordDetail (AccessRecord + the conditions in force at the time of access).</summary>
public sealed record AccessRecordDetailResource(
    Guid RecordId,
    DateTimeOffset AccessedAt,
    PersonSummaryResource Actor,
    EstablishmentSummaryResource? Establishment,
    ClinicalCategory Category,
    string ResourceDescription,
    LegalBasis LegalBasis,
    Guid? ConsentId,
    Guid? EmergencyAccessId,
    ConsentResource? ConsentAtAccessTime,
    EmergencyAccessResource? EmergencyAccess);

/// <summary>OpenAPI VerificationResult.</summary>
public sealed record VerificationResultResource(
    VerificationOutcome Result,
    DateTimeOffset CheckedAt,
    DateTimeOffset? AnchoredAt,
    string? TransactionHash,
    string? ContentHash);

/// <summary>Result of POST /dev/anchoring/run (Development only, not part of the public contract).</summary>
public sealed record DevAnchorResource(Guid AnchorId, long PeriodId, DateOnly Period, int LeafCount, AnchorStatus Status, string? TransactionHash, DateTimeOffset? AnchoredAt);
