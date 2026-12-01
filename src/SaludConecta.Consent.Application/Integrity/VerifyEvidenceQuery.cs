using System.Text.Json.Nodes;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Domain.Audit;
using SaludConecta.Consent.Domain.Consents;
using SaludConecta.Consent.Domain.Integrity;

namespace SaludConecta.Consent.Application.Integrity;

public enum VerificationOutcome
{
    MATCH_ANCHORED,
    MATCH_PENDING_ANCHOR,
    MISMATCH,
    UNVERIFIABLE,
}

/// <summary>OpenAPI VerificationResult.</summary>
public sealed record VerificationView(
    VerificationOutcome Result,
    DateTimeOffset CheckedAt,
    DateTimeOffset? AnchoredAt,
    string? TransactionHash,
    string? ContentHash);

/// <summary>US029: the patient verifies one of their access records or consent events.</summary>
public sealed record VerifyEvidenceQuery(Guid PatientId, EvidenceSubjectType SubjectType, Guid SubjectId);

/// <summary>
/// Recomputes the content hash from the current data, checks the signature and the link with the previous entry
/// and, if the entry was anchored, rebuilds its Merkle proof and compares the salted root with the one on-chain.
/// </summary>
public sealed class VerifyEvidenceQueryHandler(
    IAccessRecordRepository accessRecords,
    IConsentEventStore consentEvents,
    IEvidenceEntryRepository evidence,
    IAnchorRepository anchors,
    IEvidenceSigner signer,
    IAnchoringLedger ledger,
    TimeProvider timeProvider) : IQueryHandler<VerifyEvidenceQuery, VerificationView>
{
    public async Task<VerificationView> HandleAsync(VerifyEvidenceQuery query, CancellationToken cancellationToken)
    {
        var content = await LoadOwnedContentAsync(query, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var entry = await evidence.FindBySubjectAsync(query.SubjectType, query.SubjectId, cancellationToken);
        if (entry is null)
        {
            return new VerificationView(VerificationOutcome.UNVERIFIABLE, now, null, null, null);
        }

        VerificationView Result(VerificationOutcome outcome, Anchor? anchor = null) =>
            new(outcome, now, anchor?.AnchoredAt, anchor?.TransactionHash, entry.ContentHash);

        if (EvidenceHashing.ContentHash(content) != entry.ContentHash)
        {
            return Result(VerificationOutcome.MISMATCH);
        }

        if (!signer.Verify(EvidenceHashing.SignedBytes(entry.Link), entry.Signature, entry.SigningKeyId))
        {
            // A key this service does not hold cannot prove anything either way.
            return Result(entry.SigningKeyId == signer.KeyId ? VerificationOutcome.MISMATCH : VerificationOutcome.UNVERIFIABLE);
        }

        if (!await IsLinkedToPreviousAsync(entry, cancellationToken))
        {
            return Result(VerificationOutcome.MISMATCH);
        }

        var anchor = entry.AnchorId is { } anchorId ? await anchors.FindAsync(anchorId, cancellationToken) : null;
        if (anchor is not { Status: AnchorStatus.ANCHORED })
        {
            return Result(VerificationOutcome.MATCH_PENDING_ANCHOR);
        }

        var leaves = MerkleTree.Order(await evidence.ListByAnchorAsync(anchor.Id, cancellationToken)).Select(MerkleTree.Leaf).ToList();
        var leaf = MerkleTree.Leaf(entry);
        var index = leaves.FindIndex(candidate => candidate.AsSpan().SequenceEqual(leaf));
        if (index < 0)
        {
            return Result(VerificationOutcome.MISMATCH);
        }

        var merkleRoot = MerkleTree.RootFromProof(leaf, MerkleTree.BuildProof(leaves, index));
        var root = MerkleTree.SaltedRoot(merkleRoot, Convert.FromHexString(anchor.Salt));
        if (EvidenceHashing.Hex(merkleRoot) != anchor.MerkleRoot || EvidenceHashing.Hex(root) != anchor.Root)
        {
            return Result(VerificationOutcome.MISMATCH);
        }

        LedgerAnchor? onChain;
        try
        {
            onChain = await ledger.FindAsync(anchor.PeriodId, cancellationToken);
        }
        catch (DependencyUnavailableException)
        {
            return Result(VerificationOutcome.UNVERIFIABLE, anchor);
        }

        if (onChain is null)
        {
            return Result(VerificationOutcome.UNVERIFIABLE, anchor);
        }

        return onChain.Root.AsSpan().SequenceEqual(root)
            ? Result(VerificationOutcome.MATCH_ANCHORED, anchor)
            : Result(VerificationOutcome.MISMATCH, anchor);
    }

    private async Task<JsonObject> LoadOwnedContentAsync(VerifyEvidenceQuery query, CancellationToken cancellationToken)
    {
        (Guid PatientId, JsonObject Content)? subject = query.SubjectType switch
        {
            EvidenceSubjectType.ACCESS_RECORD => await accessRecords.FindAsync(query.SubjectId, cancellationToken) is { } record
                ? (record.PatientId, EvidenceContent.Of(record))
                : null,
            _ => await consentEvents.FindAsync(query.SubjectId, cancellationToken) is { } consentEvent
                ? (consentEvent.PatientId, EvidenceContent.Of(consentEvent))
                : null,
        };

        if (subject is null)
        {
            throw new NotFoundException(query.SubjectType == EvidenceSubjectType.ACCESS_RECORD
                ? "El registro de acceso no existe."
                : "El evento de consentimiento no existe.");
        }

        if (subject.Value.PatientId != query.PatientId)
        {
            throw new ForbiddenException("Solo puede verificar su propia información.");
        }

        return subject.Value.Content;
    }

    private async Task<bool> IsLinkedToPreviousAsync(EvidenceEntry entry, CancellationToken cancellationToken)
    {
        if (entry.Sequence == 1)
        {
            return entry.PreviousHash == EvidenceEntry.GenesisHash;
        }

        var previous = await evidence.FindByChainSequenceAsync(entry.ChainKey, entry.Sequence - 1, cancellationToken);
        return previous is not null && previous.ContentHash == entry.PreviousHash;
    }
}
