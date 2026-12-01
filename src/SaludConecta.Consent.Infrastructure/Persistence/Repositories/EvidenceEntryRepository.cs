using Microsoft.EntityFrameworkCore;
using SaludConecta.Consent.Domain.Integrity;

namespace SaludConecta.Consent.Infrastructure.Persistence.Repositories;

internal sealed class EvidenceEntryRepository(ConsentDbContext dbContext) : IEvidenceEntryRepository
{
    public Task<EvidenceEntry?> FindBySubjectAsync(EvidenceSubjectType subjectType, Guid subjectId, CancellationToken cancellationToken) =>
        dbContext.EvidenceEntries
            .AsNoTracking()
            .FirstOrDefaultAsync(entry => entry.SubjectType == subjectType && entry.SubjectId == subjectId, cancellationToken);

    public Task<EvidenceEntry?> FindByChainSequenceAsync(string chainKey, long sequence, CancellationToken cancellationToken) =>
        dbContext.EvidenceEntries
            .AsNoTracking()
            .FirstOrDefaultAsync(entry => entry.ChainKey == chainKey && entry.Sequence == sequence, cancellationToken);

    public async Task<IReadOnlyList<EvidenceEntry>> ListUnanchoredAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) =>
        await dbContext.EvidenceEntries
            .Where(entry => entry.AnchorId == null && entry.CreatedAt >= from && entry.CreatedAt < to)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<EvidenceEntry>> ListByAnchorAsync(Guid anchorId, CancellationToken cancellationToken) =>
        await dbContext.EvidenceEntries
            .AsNoTracking()
            .Where(entry => entry.AnchorId == anchorId)
            .ToListAsync(cancellationToken);
}

internal sealed class AnchorRepository(ConsentDbContext dbContext) : IAnchorRepository
{
    public void Add(Anchor anchor) => dbContext.Anchors.Add(anchor);

    public Task<Anchor?> FindAsync(Guid anchorId, CancellationToken cancellationToken) =>
        dbContext.Anchors.FirstOrDefaultAsync(anchor => anchor.Id == anchorId, cancellationToken);

    public Task<Anchor?> FindByPeriodAsync(long periodId, CancellationToken cancellationToken) =>
        dbContext.Anchors.FirstOrDefaultAsync(anchor => anchor.PeriodId == periodId, cancellationToken);

    public async Task<IReadOnlyList<Anchor>> ListUnpublishedAsync(CancellationToken cancellationToken) =>
        await dbContext.Anchors
            .AsNoTracking()
            .Where(anchor => anchor.Status != AnchorStatus.ANCHORED)
            .OrderBy(anchor => anchor.PeriodId)
            .ToListAsync(cancellationToken);
}
