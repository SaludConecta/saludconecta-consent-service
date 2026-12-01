namespace SaludConecta.Consent.Domain.Integrity;

public interface IEvidenceEntryRepository
{
    Task<EvidenceEntry?> FindBySubjectAsync(EvidenceSubjectType subjectType, Guid subjectId, CancellationToken cancellationToken);

    Task<EvidenceEntry?> FindByChainSequenceAsync(string chainKey, long sequence, CancellationToken cancellationToken);
}
