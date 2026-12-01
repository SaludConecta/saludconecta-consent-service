namespace SaludConecta.Consent.Domain.Professionals;

/// <summary>
/// Local record of a professional deactivated in IAM (ProfessionalDeactivatedEvent). From that moment the
/// professional is no longer authorized, whatever consents or emergency accesses exist.
/// </summary>
public sealed class ProfessionalDeactivation
{
    private ProfessionalDeactivation()
    {
    }

    public Guid ProfessionalId { get; private set; }

    public Guid EstablishmentId { get; private set; }

    public DateTimeOffset DeactivatedAt { get; private set; }

    public static ProfessionalDeactivation Create(Guid professionalId, Guid establishmentId, DateTimeOffset deactivatedAt) => new()
    {
        ProfessionalId = professionalId,
        EstablishmentId = establishmentId,
        DeactivatedAt = Common.Timestamps.Normalize(deactivatedAt),
    };
}

public interface IProfessionalDeactivationRepository
{
    Task<bool> IsDeactivatedAsync(Guid professionalId, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid professionalId, CancellationToken cancellationToken);

    void Add(ProfessionalDeactivation deactivation);
}
