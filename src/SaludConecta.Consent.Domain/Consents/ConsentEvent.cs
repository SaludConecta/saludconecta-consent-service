using SaludConecta.Consent.Domain.AccessRequests;
using SaludConecta.Consent.Domain.Common;
using SaludConecta.Consent.Domain.Shared;

namespace SaludConecta.Consent.Domain.Consents;

public enum ConsentEventType
{
    REQUESTED,
    GRANTED,
    DENIED,
    REVOKED,
    EXPIRED,
}

/// <summary>Who caused a consent event.</summary>
public enum ActorKind
{
    PROFESSIONAL,
    PATIENT,
    SYSTEM,
}

/// <summary>
/// Immutable fact of the consent event store (consent_events, insert-only). A stream is the life of one access
/// request: REQUESTED, then GRANTED or DENIED, then REVOKED or EXPIRED. Only identifiers and metadata: the clinical
/// justification is never part of an event.
/// </summary>
public sealed class ConsentEvent
{
    private ConsentEvent()
    {
    }

    public Guid EventId { get; private set; }

    /// <summary>Stream id = access request id.</summary>
    public Guid RequestId { get; private set; }

    public int Sequence { get; private set; }

    public ConsentEventType Type { get; private set; }

    public Guid? ConsentId { get; private set; }

    public Guid PatientId { get; private set; }

    public Guid ProfessionalId { get; private set; }

    public Guid EstablishmentId { get; private set; }

    public Purpose Purpose { get; private set; }

    /// <summary>Requested scope (REQUESTED) or granted scope (GRANTED); null otherwise.</summary>
    public Scope? Scope { get; private set; }

    public DateTimeOffset? ValidFrom { get; private set; }

    public DateTimeOffset? ValidUntil { get; private set; }

    public ActorKind ActorKind { get; private set; }

    /// <summary>professionalId, patientId or null for the system.</summary>
    public Guid? ActorId { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    internal static ConsentEvent Requested(AccessRequest request) => new()
    {
        EventId = Guid.CreateVersion7(),
        RequestId = request.Id,
        Sequence = 1,
        Type = ConsentEventType.REQUESTED,
        PatientId = request.PatientId,
        ProfessionalId = request.ProfessionalId,
        EstablishmentId = request.EstablishmentId,
        Purpose = request.Purpose,
        Scope = request.Scope,
        ActorKind = ActorKind.PROFESSIONAL,
        ActorId = request.ProfessionalId,
        OccurredAt = request.CreatedAt,
    };

    internal static ConsentEvent Denied(AccessRequest request, DateTimeOffset now) => new()
    {
        EventId = Guid.CreateVersion7(),
        RequestId = request.Id,
        Sequence = 2,
        Type = ConsentEventType.DENIED,
        PatientId = request.PatientId,
        ProfessionalId = request.ProfessionalId,
        EstablishmentId = request.EstablishmentId,
        Purpose = request.Purpose,
        ActorKind = ActorKind.PATIENT,
        ActorId = request.PatientId,
        OccurredAt = Timestamps.Normalize(now),
    };

    internal static ConsentEvent ForConsent(
        Consent consent,
        int sequence,
        ConsentEventType type,
        ActorKind actorKind,
        Guid? actorId,
        DateTimeOffset occurredAt,
        Scope? scope = null,
        DateTimeOffset? validFrom = null,
        DateTimeOffset? validUntil = null) => new()
    {
        EventId = Guid.CreateVersion7(),
        RequestId = consent.RequestId,
        Sequence = sequence,
        Type = type,
        ConsentId = consent.Id,
        PatientId = consent.PatientId,
        ProfessionalId = consent.ProfessionalId,
        EstablishmentId = consent.EstablishmentId,
        Purpose = consent.Purpose,
        Scope = scope,
        ValidFrom = validFrom,
        ValidUntil = validUntil,
        ActorKind = actorKind,
        ActorId = actorId,
        OccurredAt = Timestamps.Normalize(occurredAt),
    };
}
