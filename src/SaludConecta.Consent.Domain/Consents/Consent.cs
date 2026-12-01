using SaludConecta.Consent.Domain.AccessRequests;
using SaludConecta.Consent.Domain.Common;
using SaludConecta.Consent.Domain.Shared;

namespace SaludConecta.Consent.Domain.Consents;

public enum ConsentStatus
{
    ACTIVE,
    EXPIRED,
    REVOKED,
}

/// <summary>
/// Aggregate root with event sourcing: its state is derived only from its events (GRANTED, REVOKED, EXPIRED).
/// New events are kept in <see cref="PendingEvents"/> until the repository appends them to the store.
/// </summary>
public sealed class Consent
{
    private readonly List<ConsentEvent> _pendingEvents = [];

    private Consent()
    {
    }

    public Guid Id { get; private set; }

    public Guid RequestId { get; private set; }

    public Guid PatientId { get; private set; }

    public Guid ProfessionalId { get; private set; }

    public Guid EstablishmentId { get; private set; }

    public Purpose Purpose { get; private set; }

    public Scope Scope { get; private set; } = null!;

    public DateTimeOffset ValidFrom { get; private set; }

    public DateTimeOffset ValidUntil { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public DateTimeOffset? ExpiredAt { get; private set; }

    /// <summary>Sequence of the last applied event of the stream (optimistic concurrency).</summary>
    public int Version { get; private set; }

    /// <summary>Recorded status (what the events say).</summary>
    public ConsentStatus Status => RevokedAt is not null
        ? ConsentStatus.REVOKED
        : ExpiredAt is not null ? ConsentStatus.EXPIRED : ConsentStatus.ACTIVE;

    public IReadOnlyList<ConsentEvent> PendingEvents => _pendingEvents;

    /// <summary>Status at a given instant: an ACTIVE consent whose validity ended is already EXPIRED.</summary>
    public ConsentStatus StatusAt(DateTimeOffset instant) =>
        Status == ConsentStatus.ACTIVE && instant >= ValidUntil ? ConsentStatus.EXPIRED : Status;

    public bool IsActiveAt(DateTimeOffset instant) => StatusAt(instant) == ConsentStatus.ACTIVE && instant >= ValidFrom;

    internal static Consent Grant(AccessRequest request, Scope scope, DateTimeOffset validFrom, DateTimeOffset validUntil)
    {
        var consent = new Consent
        {
            Id = Guid.CreateVersion7(),
            RequestId = request.Id,
            PatientId = request.PatientId,
            ProfessionalId = request.ProfessionalId,
            EstablishmentId = request.EstablishmentId,
            Purpose = request.Purpose,
        };
        consent.Raise(ConsentEvent.ForConsent(
            consent,
            2,
            ConsentEventType.GRANTED,
            ActorKind.PATIENT,
            request.PatientId,
            validFrom,
            scope,
            validFrom,
            validUntil));
        return consent;
    }

    /// <summary>Only the patient revokes. A revoked or expired consent cannot be revoked again (no new event).</summary>
    public ConsentEvent Revoke(DateTimeOffset now)
    {
        var status = StatusAt(now);
        if (status == ConsentStatus.REVOKED)
        {
            throw new BusinessRuleViolationException("El consentimiento ya está revocado.");
        }

        if (status == ConsentStatus.EXPIRED)
        {
            throw new BusinessRuleViolationException("El consentimiento ya está vencido.");
        }

        return Raise(ConsentEvent.ForConsent(this, Version + 1, ConsentEventType.REVOKED, ActorKind.PATIENT, PatientId, now));
    }

    /// <summary>Records the end of validity. Returns null if the consent is not due (or not active).</summary>
    public ConsentEvent? Expire(DateTimeOffset now)
    {
        if (Status != ConsentStatus.ACTIVE || now < ValidUntil)
        {
            return null;
        }

        return Raise(ConsentEvent.ForConsent(this, Version + 1, ConsentEventType.EXPIRED, ActorKind.SYSTEM, null, now));
    }

    public void ClearPendingEvents() => _pendingEvents.Clear();

    /// <summary>Rebuilds the consent from its stream. Returns null when the stream has no GRANTED event.</summary>
    public static Consent? Rehydrate(IEnumerable<ConsentEvent> stream)
    {
        Consent? consent = null;
        foreach (var consentEvent in stream.OrderBy(e => e.Sequence))
        {
            if (consentEvent.Type == ConsentEventType.GRANTED)
            {
                consent = new Consent
                {
                    Id = consentEvent.ConsentId!.Value,
                    RequestId = consentEvent.RequestId,
                    PatientId = consentEvent.PatientId,
                    ProfessionalId = consentEvent.ProfessionalId,
                    EstablishmentId = consentEvent.EstablishmentId,
                    Purpose = consentEvent.Purpose,
                };
            }

            consent?.Apply(consentEvent);
        }

        return consent;
    }

    /// <summary>The consent as it was at an instant (e.g. the conditions in force when an access happened).</summary>
    public static Consent? RehydrateAt(IEnumerable<ConsentEvent> stream, DateTimeOffset instant) =>
        Rehydrate(stream.Where(consentEvent => consentEvent.OccurredAt <= instant));

    private ConsentEvent Raise(ConsentEvent consentEvent)
    {
        Apply(consentEvent);
        _pendingEvents.Add(consentEvent);
        return consentEvent;
    }

    private void Apply(ConsentEvent consentEvent)
    {
        switch (consentEvent.Type)
        {
            case ConsentEventType.GRANTED:
                Scope = consentEvent.Scope!;
                ValidFrom = consentEvent.ValidFrom!.Value;
                ValidUntil = consentEvent.ValidUntil!.Value;
                break;
            case ConsentEventType.REVOKED:
                RevokedAt = consentEvent.OccurredAt;
                break;
            case ConsentEventType.EXPIRED:
                ExpiredAt = consentEvent.OccurredAt;
                break;
        }

        Version = consentEvent.Sequence;
    }
}
