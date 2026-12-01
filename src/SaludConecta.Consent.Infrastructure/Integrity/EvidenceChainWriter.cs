using Microsoft.EntityFrameworkCore;
using SaludConecta.Consent.Application.Integrity;
using SaludConecta.Consent.Domain.Integrity;
using SaludConecta.Consent.Infrastructure.Persistence;

namespace SaludConecta.Consent.Infrastructure.Integrity;

/// <summary>
/// Appends signed entries to the per-patient chains. Must run inside a transaction: a PostgreSQL advisory lock per
/// chain key serializes writers of the same patient only, so other patients are never blocked.
/// </summary>
internal sealed class EvidenceChainWriter(ConsentDbContext dbContext, IEvidenceSigner signer, TimeProvider timeProvider)
{
    public async Task AppendAsync(IReadOnlyList<EvidenceSubject> subjects, CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Evidence entries must be appended inside a transaction.");
        }

        var now = timeProvider.GetUtcNow();
        // Locks are always taken in the same order to avoid deadlocks between use cases touching several chains.
        foreach (var chain in subjects.GroupBy(subject => subject.ChainKey).OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            await dbContext.Database.ExecuteSqlAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({chain.Key}, 0))",
                cancellationToken);

            var previous = await dbContext.EvidenceEntries
                .Where(entry => entry.ChainKey == chain.Key)
                .OrderByDescending(entry => entry.Sequence)
                .FirstOrDefaultAsync(cancellationToken);

            foreach (var subject in chain)
            {
                var link = EvidenceEntry.NextLink(
                    previous,
                    subject.ChainKey,
                    subject.SubjectType,
                    subject.SubjectId,
                    EvidenceHashing.ContentHash(subject.Content));
                var entry = EvidenceEntry.Create(link, signer.Sign(EvidenceHashing.SignedBytes(link)), signer.KeyId, now);
                dbContext.EvidenceEntries.Add(entry);
                previous = entry;
            }
        }
    }
}
