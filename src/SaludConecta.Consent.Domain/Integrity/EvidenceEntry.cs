using SaludConecta.Consent.Domain.Common;

namespace SaludConecta.Consent.Domain.Integrity;

/// <summary>What an evidence entry certifies.</summary>
public enum EvidenceSubjectType
{
    CONSENT_EVENT,
    ACCESS_RECORD,
}

/// <summary>
/// Link of a per-patient hash chain (insert-only). <see cref="ContentHash"/> = SHA-256(JCS(minimal content)),
/// <see cref="PreviousHash"/> = content hash of the previous entry of the same chain, and the ECDSA P-256 signature
/// covers the whole link. <see cref="AnchorId"/> is the only value set later, when the daily anchor includes it.
/// </summary>
public sealed class EvidenceEntry
{
    /// <summary>Previous hash of the first entry of a chain.</summary>
    public const string GenesisHash = "0000000000000000000000000000000000000000000000000000000000000000";

    private EvidenceEntry()
    {
    }

    public Guid Id { get; private set; }

    public EvidenceSubjectType SubjectType { get; private set; }

    public Guid SubjectId { get; private set; }

    public string ChainKey { get; private set; } = string.Empty;

    public long Sequence { get; private set; }

    public string ContentHash { get; private set; } = string.Empty;

    public string PreviousHash { get; private set; } = string.Empty;

    public string Signature { get; private set; } = string.Empty;

    public string SigningKeyId { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? AnchorId { get; private set; }

    /// <summary>Data covered by the signature, in a fixed order (see EvidenceSigning in Application).</summary>
    public EvidenceLink Link => new(ChainKey, Sequence, SubjectType, SubjectId, ContentHash, PreviousHash);

    /// <summary>Builds the next link of the chain. <paramref name="previous"/> is null for the first entry.</summary>
    public static EvidenceLink NextLink(
        EvidenceEntry? previous,
        string chainKey,
        EvidenceSubjectType subjectType,
        Guid subjectId,
        string contentHash)
    {
        if (string.IsNullOrWhiteSpace(chainKey))
        {
            throw new ArgumentException("The chain key is required.", nameof(chainKey));
        }

        if (previous is not null && previous.ChainKey != chainKey)
        {
            throw new ArgumentException("The previous entry belongs to another chain.", nameof(previous));
        }

        return new EvidenceLink(
            chainKey,
            (previous?.Sequence ?? 0) + 1,
            subjectType,
            subjectId,
            contentHash,
            previous?.ContentHash ?? GenesisHash);
    }

    public static EvidenceEntry Create(EvidenceLink link, string signature, string signingKeyId, DateTimeOffset createdAt) => new()
    {
        Id = Guid.CreateVersion7(),
        SubjectType = link.SubjectType,
        SubjectId = link.SubjectId,
        ChainKey = link.ChainKey,
        Sequence = link.Sequence,
        ContentHash = link.ContentHash,
        PreviousHash = link.PreviousHash,
        Signature = signature,
        SigningKeyId = signingKeyId,
        CreatedAt = Timestamps.Normalize(createdAt),
    };

    /// <summary>Marks the entry as included in a published anchor. An entry is anchored only once.</summary>
    public void MarkAnchored(Guid anchorId)
    {
        if (AnchorId is not null)
        {
            throw new BusinessRuleViolationException("La entrada de evidencia ya fue anclada.");
        }

        AnchorId = anchorId;
    }
}

/// <summary>The signed part of an evidence entry.</summary>
public sealed record EvidenceLink(
    string ChainKey,
    long Sequence,
    EvidenceSubjectType SubjectType,
    Guid SubjectId,
    string ContentHash,
    string PreviousHash);
