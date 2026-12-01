using System.Security.Cryptography;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Domain.Integrity;

namespace SaludConecta.Consent.Application.Integrity;

/// <summary>An anchor as recorded by the smart contract.</summary>
public sealed record LedgerAnchor(byte[] Root, DateTimeOffset AnchoredAt);

/// <summary>
/// Blockchain port (IntegrityAnchor contract). Only the salted root of a day is ever sent. Failures are reported as
/// <see cref="DependencyUnavailableException"/>.
/// </summary>
public interface IAnchoringLedger
{
    /// <summary>Publishes the root and returns the transaction hash once it is mined.</summary>
    Task<string> PublishAsync(long periodId, byte[] root, CancellationToken cancellationToken);

    /// <summary>The anchor of the period, or null if the period was not anchored.</summary>
    Task<LedgerAnchor?> FindAsync(long periodId, CancellationToken cancellationToken);
}

public sealed record AnchorView(Guid AnchorId, long PeriodId, DateOnly Period, int LeafCount, AnchorStatus Status, string? TransactionHash, DateTimeOffset? AnchoredAt)
{
    public static AnchorView From(Anchor anchor) =>
        new(anchor.Id, anchor.PeriodId, anchor.Period, anchor.LeafCount, anchor.Status, anchor.TransactionHash, anchor.AnchoredAt);
}

/// <summary>Anchors the evidence entries of one UTC day (BlockchainAnchoringJob and POST /dev/anchoring/run).</summary>
public sealed record AnchorPeriodCommand(DateOnly Period);

/// <summary>
/// 1) takes the day's unanchored entries, 2) orders them by (chainKey, sequence), 3) computes the Merkle root,
/// 4) salts it, 5) publishes only the salted root. The anchor and the entries' anchor_id are committed before the
/// transaction is sent, so a failed publication is retried later with the same root.
/// </summary>
public sealed class AnchorPeriodCommandHandler(
    IEvidenceEntryRepository evidence,
    IAnchorRepository anchors,
    IAnchoringLedger ledger,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<AnchorPeriodCommand, AnchorView?>
{
    public async Task<AnchorView?> HandleAsync(AnchorPeriodCommand command, CancellationToken cancellationToken)
    {
        var anchor = await anchors.FindByPeriodAsync(Anchor.PeriodIdOf(command.Period), cancellationToken);
        if (anchor is null)
        {
            var (start, end) = Anchor.BoundsOf(command.Period);
            var entries = MerkleTree.Order(await evidence.ListUnanchoredAsync(start, end, cancellationToken));
            if (entries.Count == 0)
            {
                return null;
            }

            var merkleRoot = MerkleTree.ComputeRoot(entries.Select(MerkleTree.Leaf).ToList());
            var salt = RandomNumberGenerator.GetBytes(32);
            var root = MerkleTree.SaltedRoot(merkleRoot, salt);
            anchor = Anchor.Create(
                command.Period,
                entries.Count,
                EvidenceHashing.Hex(merkleRoot),
                EvidenceHashing.Hex(salt),
                EvidenceHashing.Hex(root),
                timeProvider.GetUtcNow());
            anchors.Add(anchor);
            foreach (var entry in entries)
            {
                entry.MarkAnchored(anchor.Id);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        if (anchor.Status != AnchorStatus.ANCHORED)
        {
            await PublishAsync(anchor, cancellationToken);
        }

        return AnchorView.From(anchor);
    }

    private async Task PublishAsync(Anchor anchor, CancellationToken cancellationToken)
    {
        var root = Convert.FromHexString(anchor.Root);
        try
        {
            // A previous attempt may have been mined although its receipt was lost.
            var onChain = await ledger.FindAsync(anchor.PeriodId, cancellationToken);
            if (onChain is not null)
            {
                if (!onChain.Root.AsSpan().SequenceEqual(root))
                {
                    anchor.MarkFailed();
                    await unitOfWork.SaveChangesAsync(cancellationToken);
                    throw new ConflictException("El periodo ya tiene otra raíz anclada en la red.");
                }

                anchor.MarkAnchored(null, onChain.AnchoredAt);
            }
            else
            {
                var transactionHash = await ledger.PublishAsync(anchor.PeriodId, root, cancellationToken);
                var mined = await ledger.FindAsync(anchor.PeriodId, cancellationToken);
                anchor.MarkAnchored(transactionHash, mined?.AnchoredAt ?? timeProvider.GetUtcNow());
            }
        }
        catch (DependencyUnavailableException)
        {
            anchor.MarkFailed();
            await unitOfWork.SaveChangesAsync(cancellationToken);
            throw;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Retries the anchors whose publication failed (or was interrupted).</summary>
public sealed record RetryUnpublishedAnchorsCommand;

public sealed class RetryUnpublishedAnchorsCommandHandler(
    IAnchorRepository anchors,
    ICommandHandler<AnchorPeriodCommand, AnchorView?> anchorPeriod) : ICommandHandler<RetryUnpublishedAnchorsCommand, int>
{
    public async Task<int> HandleAsync(RetryUnpublishedAnchorsCommand command, CancellationToken cancellationToken)
    {
        var published = 0;
        foreach (var anchor in await anchors.ListUnpublishedAsync(cancellationToken))
        {
            var view = await anchorPeriod.HandleAsync(new AnchorPeriodCommand(anchor.Period), cancellationToken);
            published += view?.Status == AnchorStatus.ANCHORED ? 1 : 0;
        }

        return published;
    }
}
