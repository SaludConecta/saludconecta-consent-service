using System.Security.Cryptography;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SaludConecta.Consent.Infrastructure.Integrity;

namespace SaludConecta.Consent.UnitTests.Infrastructure;

public sealed class EcdsaEvidenceSignerTests
{
    private static readonly byte[] Data = "{\"chainKey\":\"p\"}"u8.ToArray();

    [Fact]
    public void Should_VerifyOwnSignature_When_DataIsUnchanged()
    {
        using var signer = new EcdsaEvidenceSigner(ECDsa.Create(ECCurve.NamedCurves.nistP256));

        var signature = signer.Sign(Data);

        Assert.True(signer.Verify(Data, signature, signer.KeyId));
    }

    [Fact]
    public void Should_FailVerification_When_DataWasModified()
    {
        using var signer = new EcdsaEvidenceSigner(ECDsa.Create(ECCurve.NamedCurves.nistP256));
        var signature = signer.Sign(Data);

        Assert.False(signer.Verify("{\"chainKey\":\"q\"}"u8.ToArray(), signature, signer.KeyId));
    }

    [Fact]
    public void Should_FailVerification_When_KeyIdIsUnknown()
    {
        using var signer = new EcdsaEvidenceSigner(ECDsa.Create(ECCurve.NamedCurves.nistP256));
        var signature = signer.Sign(Data);

        Assert.False(signer.Verify(Data, signature, "0000000000000000"));
    }

    [Fact]
    public void Should_ReuseGeneratedLocalKey_When_ServiceRestarts()
    {
        var path = Path.Combine(Path.GetTempPath(), $"evidence-{Guid.NewGuid():N}", "key.pem");
        var options = Options.Create(new EvidenceOptions { AllowGeneratedLocalKey = true, LocalKeyPath = path });

        using var first = new EcdsaEvidenceSigner(options, NullLogger<EcdsaEvidenceSigner>.Instance);
        var signature = first.Sign(Data);
        using var second = new EcdsaEvidenceSigner(options, NullLogger<EcdsaEvidenceSigner>.Instance);

        Assert.True(File.Exists(path));
        Assert.Equal(first.KeyId, second.KeyId);
        Assert.True(second.Verify(Data, signature, first.KeyId));
    }

    [Fact]
    public void Should_FailToStart_When_NoKeyIsConfiguredOutsideDevelopment()
    {
        var options = Options.Create(new EvidenceOptions { SigningKeyPath = "", AllowGeneratedLocalKey = false });

        Assert.Throws<InvalidOperationException>(() => new EcdsaEvidenceSigner(options, NullLogger<EcdsaEvidenceSigner>.Instance));
    }
}
