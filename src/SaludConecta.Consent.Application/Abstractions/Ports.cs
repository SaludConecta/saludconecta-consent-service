using SaludConecta.Consent.Application.IntegrationEvents;

namespace SaludConecta.Consent.Application.Abstractions;

/// <summary>Commits every change of the current use case in a single transaction (state, events, evidence and outbox).</summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>Stores integration events in the outbox, in the same transaction as the state change.</summary>
public interface IIntegrationEventOutbox
{
    void Enqueue(IIntegrationEvent integrationEvent);
}
