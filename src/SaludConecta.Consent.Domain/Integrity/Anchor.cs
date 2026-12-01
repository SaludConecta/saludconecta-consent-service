using SaludConecta.Consent.Domain.Common;

namespace SaludConecta.Consent.Domain.Integrity;

public enum AnchorStatus
{
    PENDING,
    ANCHORED,
    FAILED,
}

/// <summary>
/// Daily anchor (TS017): one salted Merkle root per UTC day. Only <see cref="Root"/> is published on-chain;
/// the salt stays private so the root reveals nothing about the individual hashes.
/// </summary>
public sealed class Anchor
{
    private Anchor()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>UTC day as days since the Unix epoch (periodId of the contract).</summary>
    public long PeriodId { get; private set; }

    public int LeafCount { get; private set; }

    public string MerkleRoot { get; private set; } = string.Empty;

    public string Salt { get; private set; } = string.Empty;

    /// <summary>SHA-256(merkleRoot || salt), the only value published.</summary>
    public string Root { get; private set; } = string.Empty;

    public AnchorStatus Status { get; private set; }

    public string? TransactionHash { get; private set; }

    public DateTimeOffset? AnchoredAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateOnly Period => PeriodOf(PeriodId);

    public static long PeriodIdOf(DateOnly day) => day.DayNumber - DateOnly.FromDateTime(DateTime.UnixEpoch).DayNumber;

    public static DateOnly PeriodOf(long periodId) => DateOnly.FromDayNumber((int)(DateOnly.FromDateTime(DateTime.UnixEpoch).DayNumber + periodId));

    public static (DateTimeOffset Start, DateTimeOffset End) BoundsOf(DateOnly day)
    {
        var start = new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        return (start, start.AddDays(1));
    }

    public static Anchor Create(DateOnly period, int leafCount, string merkleRoot, string salt, string root, DateTimeOffset now)
    {
        if (leafCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(leafCount), "An anchor needs at least one entry.");
        }

        return new Anchor
        {
            Id = Guid.CreateVersion7(),
            PeriodId = PeriodIdOf(period),
            LeafCount = leafCount,
            MerkleRoot = merkleRoot,
            Salt = salt,
            Root = root,
            Status = AnchorStatus.PENDING,
            CreatedAt = Timestamps.Normalize(now),
        };
    }

    public void MarkAnchored(string? transactionHash, DateTimeOffset anchoredAt)
    {
        Status = AnchorStatus.ANCHORED;
        TransactionHash = transactionHash ?? TransactionHash;
        AnchoredAt = Timestamps.Normalize(anchoredAt);
    }

    /// <summary>The root could not be published; the job retries it later with the same root.</summary>
    public void MarkFailed()
    {
        if (Status != AnchorStatus.ANCHORED)
        {
            Status = AnchorStatus.FAILED;
        }
    }
}

public interface IAnchorRepository
{
    void Add(Anchor anchor);

    Task<Anchor?> FindAsync(Guid anchorId, CancellationToken cancellationToken);

    Task<Anchor?> FindByPeriodAsync(long periodId, CancellationToken cancellationToken);

    /// <summary>Anchors created but not yet confirmed on-chain (PENDING or FAILED).</summary>
    Task<IReadOnlyList<Anchor>> ListUnpublishedAsync(CancellationToken cancellationToken);
}
