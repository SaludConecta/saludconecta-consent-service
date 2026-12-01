using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace SaludConecta.Consent.IntegrationTests.Infrastructure;

/// <summary>Issues RS256 tokens like IAM does, signed with a key that only the tests know.</summary>
public static class TestJwt
{
    public const string Issuer = "saludconecta-iam";
    public const string Audience = "saludconecta-api";

    public static readonly RsaSecurityKey SigningKey = new(RSA.Create(2048)) { KeyId = "consent-tests" };

    public static string Patient(Guid accountId, Guid patientId) =>
        Create(accountId, "PATIENT", new Claim("patientId", patientId.ToString()));

    public static string Professional(Guid accountId, Guid establishmentId) =>
        Create(accountId, "PROFESSIONAL", new Claim("establishmentId", establishmentId.ToString()));

    public static string Admin(Guid accountId, Guid establishmentId) =>
        Create(accountId, "ADMIN", new Claim("establishmentId", establishmentId.ToString()));

    public static string Service(string clientId = "consultation-service") =>
        Create(null, "SERVICE", new Claim("sub", clientId));

    public static string Create(Guid? accountId, string role, params Claim[] extraClaims) =>
        CreateWithKey(SigningKey, accountId, role, extraClaims);

    public static string CreateWithKey(SecurityKey key, Guid? accountId, string role, params Claim[] extraClaims)
    {
        var claims = new Dictionary<string, object> { ["role"] = role };
        if (accountId is { } id)
        {
            claims["sub"] = id.ToString();
            claims["sid"] = Guid.NewGuid().ToString();
        }

        foreach (var claim in extraClaims)
        {
            claims[claim.Type] = claim.Value;
        }

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            Claims = claims,
            Expires = DateTime.UtcNow.AddMinutes(10),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256),
        });
    }
}
