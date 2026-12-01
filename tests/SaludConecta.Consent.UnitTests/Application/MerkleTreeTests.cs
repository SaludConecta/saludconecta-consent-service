using System.Security.Cryptography;
using System.Text;
using SaludConecta.Consent.Application.Integrity;

namespace SaludConecta.Consent.UnitTests.Application;

public sealed class MerkleTreeTests
{
    [Fact]
    public void Should_UseLeafAsRoot_When_ThereIsOneLeaf()
    {
        var leaf = Hash("a");

        Assert.Equal(leaf, MerkleTree.ComputeRoot([leaf]));
    }

    [Fact]
    public void Should_DuplicateLastLeaf_When_NumberOfLeavesIsOdd()
    {
        var (a, b, c) = (Hash("a"), Hash("b"), Hash("c"));
        var expected = Node(Node(a, b), Node(c, c));

        Assert.Equal(expected, MerkleTree.ComputeRoot([a, b, c]));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(8)]
    [InlineData(13)]
    public void Should_RebuildRootFromProof_When_AnyLeafIsProven(int count)
    {
        var leaves = Enumerable.Range(0, count).Select(i => Hash(i.ToString(System.Globalization.CultureInfo.InvariantCulture))).ToList();
        var root = MerkleTree.ComputeRoot(leaves);

        for (var index = 0; index < count; index++)
        {
            Assert.Equal(root, MerkleTree.RootFromProof(leaves[index], MerkleTree.BuildProof(leaves, index)));
        }
    }

    [Fact]
    public void Should_FailProof_When_LeafWasAltered()
    {
        var leaves = new[] { Hash("a"), Hash("b"), Hash("c"), Hash("d") };
        var proof = MerkleTree.BuildProof(leaves, 2);

        Assert.NotEqual(MerkleTree.ComputeRoot(leaves), MerkleTree.RootFromProof(Hash("x"), proof));
    }

    [Fact]
    public void Should_ChangePublishedRoot_When_SaltChanges()
    {
        var merkleRoot = Hash("root");

        Assert.Equal(Node(merkleRoot, Hash("salt")), MerkleTree.SaltedRoot(merkleRoot, Hash("salt")));
        Assert.NotEqual(MerkleTree.SaltedRoot(merkleRoot, Hash("s1")), MerkleTree.SaltedRoot(merkleRoot, Hash("s2")));
    }

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));

    private static byte[] Node(byte[] left, byte[] right) => SHA256.HashData([.. left, .. right]);
}
