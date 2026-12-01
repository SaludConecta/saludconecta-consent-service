using System.Security.Cryptography;
using SaludConecta.Consent.Domain.Integrity;

namespace SaludConecta.Consent.Application.Integrity;

/// <summary>One step of a Merkle proof: the sibling hash and whether it goes on the left.</summary>
public sealed record MerkleProofStep(byte[] Sibling, bool SiblingIsLeft);

/// <summary>
/// SHA-256 Merkle tree of the daily anchor (TS017). Leaves are ordered by (chainKey, sequence); a node is
/// SHA-256(left || right); a level with an odd number of nodes duplicates its last node; one leaf is its own root.
/// </summary>
public static class MerkleTree
{
    /// <summary>Leaf of an entry: SHA-256 of its signed link, so the chain position and the content are both covered.</summary>
    public static byte[] Leaf(EvidenceEntry entry) => SHA256.HashData(EvidenceHashing.SignedBytes(entry.Link));

    /// <summary>Canonical leaf order of an anchor (ordinal, independent of the database collation).</summary>
    public static IReadOnlyList<EvidenceEntry> Order(IEnumerable<EvidenceEntry> entries) =>
        entries.OrderBy(entry => entry.ChainKey, StringComparer.Ordinal).ThenBy(entry => entry.Sequence).ToList();

    public static byte[] ComputeRoot(IReadOnlyList<byte[]> leaves)
    {
        if (leaves.Count == 0)
        {
            throw new ArgumentException("A Merkle tree needs at least one leaf.", nameof(leaves));
        }

        var level = leaves.ToList();
        while (level.Count > 1)
        {
            level = NextLevel(level);
        }

        return level[0];
    }

    public static IReadOnlyList<MerkleProofStep> BuildProof(IReadOnlyList<byte[]> leaves, int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, leaves.Count);

        var proof = new List<MerkleProofStep>();
        var level = leaves.ToList();
        while (level.Count > 1)
        {
            if (level.Count % 2 == 1)
            {
                level.Add(level[^1]);
            }

            var isRight = index % 2 == 1;
            proof.Add(new MerkleProofStep(level[isRight ? index - 1 : index + 1], isRight));
            level = NextLevel(level);
            index /= 2;
        }

        return proof;
    }

    public static byte[] RootFromProof(byte[] leaf, IEnumerable<MerkleProofStep> proof) =>
        proof.Aggregate(leaf, (node, step) => step.SiblingIsLeft ? Node(step.Sibling, node) : Node(node, step.Sibling));

    /// <summary>Published root: SHA-256(merkleRoot || salt).</summary>
    public static byte[] SaltedRoot(byte[] merkleRoot, byte[] salt) => SHA256.HashData([.. merkleRoot, .. salt]);

    private static List<byte[]> NextLevel(List<byte[]> level)
    {
        if (level.Count % 2 == 1)
        {
            level.Add(level[^1]);
        }

        var next = new List<byte[]>(level.Count / 2);
        for (var i = 0; i < level.Count; i += 2)
        {
            next.Add(Node(level[i], level[i + 1]));
        }

        return next;
    }

    private static byte[] Node(byte[] left, byte[] right) => SHA256.HashData([.. left, .. right]);
}
