using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SaludConecta.Consent.Application.Integrity;

namespace SaludConecta.Consent.Infrastructure.Integrity;

/// <summary>ECDSA P-256 / SHA-256 signer of evidence links (signature in IEEE P1363 format, base64).</summary>
internal sealed class EcdsaEvidenceSigner : IEvidenceSigner, IDisposable
{
    private readonly ECDsa _key;

    public EcdsaEvidenceSigner(IOptions<EvidenceOptions> options, ILogger<EcdsaEvidenceSigner> logger)
    {
        _key = LoadKey(options.Value, logger);
        KeyId = ComputeKeyId(_key);
    }

    internal EcdsaEvidenceSigner(ECDsa key)
    {
        _key = key;
        KeyId = ComputeKeyId(key);
    }

    public string KeyId { get; }

    public string Sign(byte[] data) =>
        Convert.ToBase64String(_key.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation));

    public bool Verify(byte[] data, string signature, string keyId)
    {
        if (!string.Equals(keyId, KeyId, StringComparison.Ordinal))
        {
            return false;
        }

        try
        {
            return _key.VerifyData(
                data,
                Convert.FromBase64String(signature),
                HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public void Dispose() => _key.Dispose();

    internal static string ComputeKeyId(ECDsa key) =>
        Convert.ToHexStringLower(SHA256.HashData(key.ExportSubjectPublicKeyInfo()))[..16];

    private static ECDsa LoadKey(EvidenceOptions options, ILogger logger)
    {
        if (!string.IsNullOrWhiteSpace(options.SigningKeyPath))
        {
            return Import(File.ReadAllText(options.SigningKeyPath));
        }

        if (!options.AllowGeneratedLocalKey)
        {
            throw new InvalidOperationException("Evidence:SigningKeyPath is not configured.");
        }

        var path = Path.GetFullPath(options.LocalKeyPath);
        if (File.Exists(path))
        {
            return Import(File.ReadAllText(path));
        }

        var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, key.ExportPkcs8PrivateKeyPem());
        logger.LogWarning("Generated a local evidence signing key at {Path}. Never use it outside Development.", path);
        return key;
    }

    private static ECDsa Import(string pem)
    {
        var key = ECDsa.Create();
        key.ImportFromPem(pem);
        if (key.KeySize != 256)
        {
            key.Dispose();
            throw new InvalidOperationException("The evidence signing key must be ECDSA P-256.");
        }

        return key;
    }
}
