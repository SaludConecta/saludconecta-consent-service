using SaludConecta.Consent.Domain.AccessRequests;

namespace SaludConecta.Consent.Domain.Consents;

public interface IAccessRequestRepository
{
    void Add(AccessRequest request);

    Task<AccessRequest?> FindAsync(Guid requestId, CancellationToken cancellationToken);

    Task<bool> ExistsPendingAsync(Guid professionalId, Guid patientId, CancellationToken cancellationToken);
}

/// <summary>Event store of the consent lifecycle (consent_events, insert-only).</summary>
public interface IConsentEventStore
{
    void Append(ConsentEvent consentEvent);

    Task<IReadOnlyList<ConsentEvent>> LoadStreamAsync(Guid requestId, CancellationToken cancellationToken);

    Task<ConsentEvent?> FindAsync(Guid eventId, CancellationToken cancellationToken);
}

/// <summary>Loads consents from their events and saves new events together with the read projection.</summary>
public interface IConsentRepository
{
    Task<Consent?> GetAsync(Guid consentId, CancellationToken cancellationToken);

    /// <summary>Appends the pending events and refreshes the projection (same transaction).</summary>
    Task SaveAsync(Consent consent, CancellationToken cancellationToken);
}
