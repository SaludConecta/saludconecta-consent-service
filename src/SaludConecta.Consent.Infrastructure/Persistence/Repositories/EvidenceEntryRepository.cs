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
}
