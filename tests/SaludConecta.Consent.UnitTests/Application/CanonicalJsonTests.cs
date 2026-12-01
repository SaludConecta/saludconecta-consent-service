using System.Text.Json.Nodes;
using SaludConecta.Consent.Application.Integrity;

namespace SaludConecta.Consent.UnitTests.Application;

public sealed class CanonicalJsonTests
{
    [Fact]
    public void Should_SortMembersByUtf16CodeUnits_When_SerializingObject()
    {
        // RFC 8785, section 3.2.3 (sorting example).
        var node = JsonNode.Parse("""{"\u20ac":"Euro Sign","\r":"Carriage Return","\ufb33":"Hebrew Letter Dalet With Dagesh","1":"One","\ud83d\ude00":"Emoji: Grinning Face","\u0080":"Control","\u00f6":"Latin Small Letter O With Diaeresis"}""");

        var canonical = CanonicalJson.Serialize(node);

        Assert.Equal(
            "{\"\\r\":\"Carriage Return\",\"1\":\"One\",\"\u0080\":\"Control\",\"\u00f6\":\"Latin Small Letter O With Diaeresis\",\"\u20ac\":\"Euro Sign\",\"\ud83d\ude00\":\"Emoji: Grinning Face\",\"\ufb33\":\"Hebrew Letter Dalet With Dagesh\"}",
            canonical);
    }

    [Fact]
    public void Should_UseMinimalEscaping_When_SerializingStrings()
    {
        // RFC 8785, section 3.2.2.2 (string part of the example).
        var node = new JsonObject { ["string"] = "€$\u000f\nA'B\"\\\\\"/", ["literals"] = new JsonArray(null, true, false) };

        var canonical = CanonicalJson.Serialize(node);

        Assert.Equal("{\"literals\":[null,true,false],\"string\":\"€$\\u000f\\nA'B\\\"\\\\\\\\\\\"/\"}", canonical);
    }

    [Fact]
    public void Should_WriteIntegersWithoutDecoration_When_SerializingNumbers()
    {
        var node = new JsonObject { ["b"] = 42L, ["a"] = -7, ["nested"] = new JsonObject { ["z"] = 0, ["y"] = new JsonArray(3, 2, 1) } };

        Assert.Equal("{\"a\":-7,\"b\":42,\"nested\":{\"y\":[3,2,1],\"z\":0}}", CanonicalJson.Serialize(node));
    }

    [Fact]
    public void Should_Reject_When_NumberIsNotInteger()
    {
        var node = new JsonObject { ["value"] = 4.5 };

        Assert.Throws<NotSupportedException>(() => CanonicalJson.Serialize(node));
    }

    [Fact]
    public void Should_ProduceSameText_When_MembersAreInsertedInDifferentOrder()
    {
        var first = new JsonObject { ["patientId"] = "p", ["category"] = "ALLERGIES", ["count"] = 1 };
        var second = new JsonObject { ["count"] = 1, ["category"] = "ALLERGIES", ["patientId"] = "p" };

        Assert.Equal(CanonicalJson.Serialize(first), CanonicalJson.Serialize(second));
    }
}
