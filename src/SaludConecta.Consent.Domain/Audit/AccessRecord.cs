using SaludConecta.Consent.Domain.Common;
using SaludConecta.Consent.Domain.Shared;

namespace SaludConecta.Consent.Domain.Audit;

/// <summary>Legal basis of an access to clinical information.</summary>
public enum LegalBasis
{
    CONSENT,
    EMERGENCY,
    OWNER,
}

/// <summary>Who accessed: a professional (with a consent or emergency access) or the patient themself.</summary>
public enum AccessActorRole
{
    PROFESSIONAL,
    PATIENT,
}

/// <summary>
/// Insert-only record of an access to clinical information (TS016). It references the resource (category,
/// description, identifiers) but never contains clinical content.
/// </summary>
public sealed class AccessRecord
{
    public const int ResourceDescriptionMaxLength = 200;
    public const int MaxResourceIds = 200;
    public const int ResourceIdMaxLength = 200;

    private AccessRecord()
    {
    }

    public Guid Id { get; private set; }

    public Guid ActorId { get; private set; }

    public AccessActorRole ActorRole { get; private set; }

    public Guid PatientId { get; private set; }

    public Guid? EstablishmentId { get; private set; }

    public ClinicalCategory Category { get; private set; }

    public string ResourceDescription { get; private set; } = string.Empty;

    public IReadOnlyList<string> ResourceIds { get; private set; } = [];

    public LegalBasis LegalBasis { get; private set; }

    public Guid? ConsentId { get; private set; }

    public Guid? EmergencyAccessId { get; private set; }

    public DateTimeOffset AccessedAt { get; private set; }

    public static AccessRecord Create(
        Guid actorId,
        AccessActorRole actorRole,
        Guid patientId,
        Guid? establishmentId,
        ClinicalCategory category,
        string resourceDescription,
        IReadOnlyList<string> resourceIds,
        LegalBasis legalBasis,
        Guid? consentId,
        Guid? emergencyAccessId,
        DateTimeOffset now)
    {
        var expectedRole = legalBasis == LegalBasis.OWNER ? AccessActorRole.PATIENT : AccessActorRole.PROFESSIONAL;
        if (actorRole != expectedRole)
        {
            throw new DomainValidationException("legalBasis", "La base legal no corresponde al rol de quien accede.");
        }

        if ((legalBasis == LegalBasis.CONSENT) != consentId.HasValue || (legalBasis == LegalBasis.EMERGENCY) != emergencyAccessId.HasValue)
        {
            throw new DomainValidationException("legalBasis", "Indique solo el consentimiento o el acceso de emergencia que corresponde a la base legal.");
        }

        return new AccessRecord
        {
            Id = Guid.CreateVersion7(),
            ActorId = actorId,
            ActorRole = actorRole,
            PatientId = patientId,
            EstablishmentId = establishmentId,
            Category = category,
            ResourceDescription = resourceDescription,
            ResourceIds = resourceIds.ToList(),
            LegalBasis = legalBasis,
            ConsentId = consentId,
            EmergencyAccessId = emergencyAccessId,
            AccessedAt = Timestamps.Normalize(now),
        };
    }
}

public interface IAccessRecordRepository
{
    void Add(AccessRecord record);

    Task<AccessRecord?> FindAsync(Guid recordId, CancellationToken cancellationToken);

    /// <summary>Accesses to the patient's information, most recent first; [from, to) and establishment are optional.</summary>
    Task<(IReadOnlyList<AccessRecord> Items, int Total)> ListForPatientAsync(
        Guid patientId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        Guid? establishmentId,
        int skip,
        int take,
        CancellationToken cancellationToken);
}
