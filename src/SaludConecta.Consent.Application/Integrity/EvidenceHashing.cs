using System.Security.Cryptography;
using System.Text.Json.Nodes;
using SaludConecta.Consent.Domain.Integrity;

namespace SaludConecta.Consent.Application.Integrity;

/// <summary>Hashes used by the evidence chain. Hashes are lowercase hexadecimal SHA-256.</summary>
public static class EvidenceHashing
{
    /// <summary>contentHash = SHA-256(JCS(content)).</summary>
    public static string ContentHash(JsonObject content) => Hex(SHA256.HashData(CanonicalJson.SerializeToUtf8(content)));

    /// <summary>Bytes covered by the ECDSA signature of an entry: JCS of the whole link.</summary>
    public static byte[] SignedBytes(EvidenceLink link) => CanonicalJson.SerializeToUtf8(new JsonObject
    {
        ["chainKey"] = link.ChainKey,
        ["sequence"] = link.Sequence,
        ["subjectType"] = link.SubjectType.ToString(),
        ["subjectId"] = link.SubjectId.ToString(),
        ["contentHash"] = link.ContentHash,
        ["previousHash"] = link.PreviousHash,
    });

    public static string Hex(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(bytes);
}
