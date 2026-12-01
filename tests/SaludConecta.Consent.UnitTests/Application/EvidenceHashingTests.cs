using System.Text.Json.Nodes;
using SaludConecta.Consent.Application.Integrity;
using SaludConecta.Consent.Domain.Integrity;

namespace SaludConecta.Consent.UnitTests.Application;

public sealed class EvidenceHashingTests
{
    [Fact]
    public void Should_HashCanonicalJson_When_ComputingContentHash()
    {
        // SHA-256 of the UTF-8 text {"a":1,"b":"x"}
        var content = new JsonObject { ["b"] = "x", ["a"] = 1 };

        Assert.Equal(
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData("{\"a\":1,\"b\":\"x\"}"u8)),
            EvidenceHashing.ContentHash(content));
    }

    [Fact]
    public void Should_ChangeHash_When_ContentChanges()
    {
        var original = new JsonObject { ["category"] = "ALLERGIES" };
        var tampered = new JsonObject { ["category"] = "DOCUMENTS" };

        Assert.NotEqual(EvidenceHashing.ContentHash(original), EvidenceHashing.ContentHash(tampered));
    }

    [Fact]
    public void Should_CoverEveryLinkField_When_BuildingSignedBytes()
    {
        var link = new EvidenceLink("chain", 2, EvidenceSubjectType.ACCESS_RECORD, Guid.Parse("11111111-1111-1111-1111-111111111111"), "aa", "bb");

        var text = System.Text.Encoding.UTF8.GetString(EvidenceHashing.SignedBytes(link));

        Assert.Equal(
            "{\"chainKey\":\"chain\",\"contentHash\":\"aa\",\"previousHash\":\"bb\",\"sequence\":2,\"subjectId\":\"11111111-1111-1111-1111-111111111111\",\"subjectType\":\"ACCESS_RECORD\"}",
            text);
    }
}
