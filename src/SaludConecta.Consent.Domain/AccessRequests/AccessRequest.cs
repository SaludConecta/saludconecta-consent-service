using SaludConecta.Consent.Domain.Common;
using SaludConecta.Consent.Domain.Consents;
using SaludConecta.Consent.Domain.Shared;

namespace SaludConecta.Consent.Domain.AccessRequests;

public enum AccessRequestStatus
{
    PENDING,
    GRANTED,
    DENIED,
    EXPIRED,
}

/// <summary>
/// Aggregate root: a professional asks a patient for access to some categories, for some time, with a clinical
/// justification. Only the patient decides. Granting creates a <see cref="Consents.Consent"/>.
/// </summary>
public sealed class AccessRequest
{
    private AccessRequest()
    {
    }

    public Guid Id { get; private set; }

    public Guid PatientId { get; private set; }

    public Guid ProfessionalId { get; private set; }

    public Guid EstablishmentId { get; private set; }

    public Purpose Purpose { get; private set; }

    public Scope Scope { get; private set; } = null!;

    public int ValidityHours { get; private set; }

    public AccessJustification Justification { get; private set; } = null!;

    public AccessRequestStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public Guid? ConsentId { get; private set; }

    public static (AccessRequest Request, ConsentEvent Requested) Create(
        Guid professionalId,
        Guid establishmentId,
        Guid patientId,
        Purpose purpose,
        Scope scope,
        int validityHours,
        AccessJustification justification,
        DateTimeOffset now)
    {
        var request = new AccessRequest
        {
            Id = Guid.CreateVersion7(),
            PatientId = patientId,
            ProfessionalId = professionalId,
            EstablishmentId = establishmentId,
            Purpose = purpose,
            Scope = scope,
            ValidityHours = Domain.AccessRequests.ValidityHours.Validate(validityHours),
            Justification = justification,
            Status = AccessRequestStatus.PENDING,
            CreatedAt = Timestamps.Normalize(now),
        };
        return (request, ConsentEvent.Requested(request));
    }

    public bool IsAddressedTo(Guid patientId) => PatientId == patientId;

    /// <summary>
    /// The patient authorizes. They may reduce the scope or the validity, never extend them.
    /// </summary>
    public Consents.Consent Grant(Scope? reducedScope, int? reducedValidityHours, DateTimeOffset now)
    {
        EnsurePending();
        var scope = reducedScope ?? Scope;
        if (!scope.IsSubsetOf(Scope))
        {
            throw new DomainValidationException("scope", "Solo puede autorizar categorías incluidas en la solicitud.");
        }

        var hours = reducedValidityHours ?? ValidityHours;
        if (hours < Domain.AccessRequests.ValidityHours.Min || hours > ValidityHours)
        {
            throw new DomainValidationException("validityHours", $"La vigencia debe estar entre 1 y {ValidityHours} horas.");
        }

        var decidedAt = Timestamps.Normalize(now);
        var consent = Consents.Consent.Grant(this, scope, decidedAt, decidedAt.AddHours(hours));
        Status = AccessRequestStatus.GRANTED;
        DecidedAt = decidedAt;
        ConsentId = consent.Id;
        return consent;
    }

    public ConsentEvent Deny(DateTimeOffset now)
    {
        EnsurePending();
        Status = AccessRequestStatus.DENIED;
        DecidedAt = Timestamps.Normalize(now);
        return ConsentEvent.Denied(this, DecidedAt.Value);
    }

    private void EnsurePending()
    {
        if (Status != AccessRequestStatus.PENDING)
        {
            throw new BusinessRuleViolationException("La solicitud ya fue respondida.");
        }
    }
}
