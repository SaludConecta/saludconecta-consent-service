using System.Text.Json.Nodes;
using SaludConecta.Consent.Domain.Integrity;

namespace SaludConecta.Consent.Application.Integrity;

/// <summary>Something that must be certified by an evidence entry, with its minimal content (identifiers only).</summary>
public sealed record EvidenceSubject(EvidenceSubjectType SubjectType, Guid SubjectId, string ChainKey, JsonObject Content);

/// <summary>
/// Queues evidence entries for the current use case. They are chained, signed and stored by the unit of work in the
/// same transaction as the state change (TS004).
/// </summary>
public interface IEvidenceRecorder
{
    void Record(EvidenceSubject subject);
}

/// <summary>ECDSA P-256 signature of evidence links. Signatures are base64 (IEEE P1363 r||s).</summary>
public interface IEvidenceSigner
{
    /// <summary>Identifier of the active public key (first 16 hex chars of SHA-256 of its SubjectPublicKeyInfo).</summary>
    string KeyId { get; }

    string Sign(byte[] data);

    /// <summary>False when the signature does not match or was made with an unknown key.</summary>
    bool Verify(byte[] data, string signature, string keyId);
}
