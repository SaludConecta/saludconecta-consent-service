using System.Collections.Concurrent;
using System.Security.Cryptography;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Application.Integrity;

namespace SaludConecta.Consent.IntegrationTests.Infrastructure;

/// <summary>Stands in for the IntegrityAnchor contract: one root per period, records exactly what is published.</summary>
public sealed class InMemoryAnchoringLedger : IAnchoringLedger
{
    private readonly ConcurrentDictionary<long, LedgerAnchor> _anchors = new();

    public bool Unavailable { get; set; }

    public IReadOnlyDictionary<long, LedgerAnchor> Anchors => _anchors;

    public Task<string> PublishAsync(long periodId, byte[] root, CancellationToken cancellationToken)
    {
        ThrowIfUnavailable();
        if (!_anchors.TryAdd(periodId, new LedgerAnchor(root.ToArray(), DateTimeOffset.UtcNow)))
        {
            throw new DependencyUnavailableException("PeriodAlreadyAnchored");
        }

        return Task.FromResult("0x" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)));
    }

    public Task<LedgerAnchor?> FindAsync(long periodId, CancellationToken cancellationToken)
    {
        ThrowIfUnavailable();
        return Task.FromResult(_anchors.GetValueOrDefault(periodId));
    }

    /// <summary>Simulates someone else's root on-chain (the stored anchor no longer matches).</summary>
    public void Overwrite(long periodId, byte[] root) => _anchors[periodId] = new LedgerAnchor(root, DateTimeOffset.UtcNow);

    private void ThrowIfUnavailable()
    {
        if (Unavailable)
        {
            throw new DependencyUnavailableException("La red blockchain no está disponible.");
        }
    }
}
