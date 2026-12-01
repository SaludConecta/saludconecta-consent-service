namespace SaludConecta.Consent.Infrastructure.Persistence.ReadModels;

/// <summary>Row of the consents projection (read model of the event-sourced Consent). Rebuilt from consent_events.</summary>
public sealed class ConsentProjection
{
    public Guid ConsentId { get; set; }

    public Guid RequestId { get; set; }

    public Guid PatientId { get; set; }

    public Guid ProfessionalId { get; set; }

    public Guid EstablishmentId { get; set; }

    public string Purpose { get; set; } = string.Empty;

    public string Scope { get; set; } = string.Empty;

    public DateTimeOffset ValidFrom { get; set; }

    public DateTimeOffset ValidUntil { get; set; }

    /// <summary>Recorded status (ACTIVE, EXPIRED, REVOKED); queries also treat ACTIVE past ValidUntil as EXPIRED.</summary>
    public string Status { get; set; } = string.Empty;

    public DateTimeOffset? RevokedAt { get; set; }

    public DateTimeOffset? ExpiredAt { get; set; }

    public int Version { get; set; }
}
