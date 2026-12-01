using SaludConecta.Consent.Domain.Common;
using SaludConecta.Consent.Domain.Shared;

namespace SaludConecta.Consent.Domain.Emergency;

public enum EmergencyReason
{
    UNCONSCIOUS_PATIENT,
    LIFE_THREATENING,
    UNABLE_TO_CONSENT,
    OTHER,
}

public enum ReviewStatus
{
    PENDING,
    JUSTIFIED,
    NOT_JUSTIFIED,
}

/// <summary>
/// Aggregate root: break-the-glass access (US035). Fixed scope, 24 hours, not renewable (a new access needs its own
/// justification), reviewed afterwards by an administrator of the establishment (TS021).
/// </summary>
public sealed class EmergencyAccess
{
    public const int DurationHours = 24;
    public const int JustificationMinLength = 20;
    public const int JustificationMaxLength = 500;
    public const int ObservationMinLength = 5;
    public const int ObservationMaxLength = 500;

    /// <summary>Allergies, diagnoses, medications and latest results. Never documents nor the full history.</summary>
    public static readonly Scope FixedScope = Scope.Of(
        ClinicalCategory.ALLERGIES,
        ClinicalCategory.CONDITIONS,
        ClinicalCategory.MEDICATIONS,
        ClinicalCategory.OBSERVATIONS);

    private EmergencyAccess()
    {
    }

    public Guid Id { get; private set; }

    public Guid PatientId { get; private set; }

    public Guid ProfessionalId { get; private set; }

    public Guid EstablishmentId { get; private set; }

    public EmergencyReason Reason { get; private set; }

    public string Justification { get; private set; } = string.Empty;

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset EndsAt { get; private set; }

    public Scope Scope { get; private set; } = FixedScope;

    public ReviewStatus ReviewStatus { get; private set; }

    public Guid? ReviewedBy { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public string? ReviewObservation { get; private set; }

    public static string ValidateJustification(string? justification)
    {
        var trimmed = justification?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DomainValidationException("justification", "La justificación del acceso de emergencia es obligatoria.");
        }

        if (trimmed.Length < JustificationMinLength)
        {
            throw new DomainValidationException("justification", $"La justificación debe tener al menos {JustificationMinLength} caracteres.");
        }

        if (trimmed.Length > JustificationMaxLength)
        {
            throw new DomainValidationException("justification", $"La justificación admite como máximo {JustificationMaxLength} caracteres.");
        }

        return trimmed;
    }

    public static EmergencyAccess Activate(
        Guid professionalId,
        Guid establishmentId,
        Guid patientId,
        EmergencyReason reason,
        string justification,
        DateTimeOffset now)
    {
        var startsAt = Timestamps.Normalize(now);
        return new EmergencyAccess
        {
            Id = Guid.CreateVersion7(),
            PatientId = patientId,
            ProfessionalId = professionalId,
            EstablishmentId = establishmentId,
            Reason = reason,
            Justification = ValidateJustification(justification),
            StartsAt = startsAt,
            EndsAt = startsAt.AddHours(DurationHours),
            Scope = FixedScope,
            ReviewStatus = ReviewStatus.PENDING,
        };
    }

    public bool IsActiveAt(DateTimeOffset instant) => instant >= StartsAt && instant < EndsAt;

    /// <summary>TS021: an administrator records whether the access was justified. Only once.</summary>
    public void Review(Guid adminId, ReviewStatus decision, string? observation, DateTimeOffset now)
    {
        if (decision == ReviewStatus.PENDING)
        {
            throw new DomainValidationException("decision", "La decisión debe ser JUSTIFIED o NOT_JUSTIFIED.");
        }

        var trimmed = observation?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length < ObservationMinLength)
        {
            throw new DomainValidationException("observation", $"La observación debe tener al menos {ObservationMinLength} caracteres.");
        }

        if (trimmed.Length > ObservationMaxLength)
        {
            throw new DomainValidationException("observation", $"La observación admite como máximo {ObservationMaxLength} caracteres.");
        }

        if (ReviewStatus != ReviewStatus.PENDING)
        {
            throw new BusinessRuleViolationException("El acceso de emergencia ya fue revisado.");
        }

        ReviewStatus = decision;
        ReviewedBy = adminId;
        ReviewedAt = Timestamps.Normalize(now);
        ReviewObservation = trimmed;
    }
}

public interface IEmergencyAccessRepository
{
    void Add(EmergencyAccess emergencyAccess);

    Task<EmergencyAccess?> FindAsync(Guid emergencyAccessId, CancellationToken cancellationToken);

    /// <summary>Emergency accesses of the professional over the patient that are in force now.</summary>
    Task<IReadOnlyList<EmergencyAccess>> ListActiveAsync(Guid professionalId, Guid patientId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Accesses of the professional that started in (from, to].</summary>
    Task<int> CountStartedBetweenAsync(Guid professionalId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);

    Task<(IReadOnlyList<EmergencyAccess> Items, int Total)> ListByEstablishmentAsync(
        Guid establishmentId,
        ReviewStatus? reviewStatus,
        int skip,
        int take,
        CancellationToken cancellationToken);
}
