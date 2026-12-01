namespace SaludConecta.Consent.Domain.Integrity;

public interface IEvidenceEntryRepository
{
    Task<EvidenceEntry?> FindBySubjectAsync(EvidenceSubjectType subjectType, Guid subjectId, CancellationToken cancellationToken);

    Task<EvidenceEntry?> FindByChainSequenceAsync(string chainKey, long sequence, CancellationToken cancellationToken);

    /// <summary>Entries created in [from, to) not yet included in an anchor (tracked: they are marked anchored).</summary>
    Task<IReadOnlyList<EvidenceEntry>> ListUnanchoredAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);

    Task<IReadOnlyList<EvidenceEntry>> ListByAnchorAsync(Guid anchorId, CancellationToken cancellationToken);
}
