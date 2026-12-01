namespace SaludConecta.Consent.Infrastructure.Integrity;

/// <summary>Evidence__SigningKeyPath (local-env convention).</summary>
public sealed class EvidenceOptions
{
    public const string SectionName = "Evidence";

    /// <summary>PEM file with the ECDSA P-256 private key. In production it comes from a KMS-backed secret.</summary>
    public string? SigningKeyPath { get; set; }

    /// <summary>
    /// Only Development and tests: when <see cref="SigningKeyPath"/> is empty, a local key is generated (once) at
    /// <see cref="LocalKeyPath"/>, so it survives restarts and old signatures stay verifiable.
    /// </summary>
    public bool AllowGeneratedLocalKey { get; set; }

    public string LocalKeyPath { get; set; } = "keys/evidence-signing-key.pem";
}
