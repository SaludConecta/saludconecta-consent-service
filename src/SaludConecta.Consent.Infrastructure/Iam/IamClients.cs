using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Exceptions;

namespace SaludConecta.Consent.Infrastructure.Iam;

/// <summary>GET /internal/v1/users/{userId} (IAM). Found users are cached briefly: names rarely change.</summary>
internal sealed class IamIdentityDirectory(HttpClient httpClient, IMemoryCache cache, ILogger<IamIdentityDirectory> logger)
    : IIdentityDirectory
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    public async Task<DirectoryUser?> FindUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var cacheKey = $"iam-user:{userId}";
        if (cache.TryGetValue(cacheKey, out DirectoryUser? cached))
        {
            return cached;
        }

        try
        {
            using var response = await httpClient.GetAsync($"internal/v1/users/{userId}", cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("IAM user lookup for {UserId} returned HTTP {StatusCode}", userId, (int)response.StatusCode);
                throw new DependencyUnavailableException("IAM no está disponible.");
            }

            var body = await response.Content.ReadFromJsonAsync<InternalUserBody>(cancellationToken)
                       ?? throw new DependencyUnavailableException("IAM devolvió una respuesta vacía.");
            var user = new DirectoryUser(
                body.UserId,
                body.Role,
                body.FullName,
                body.Establishment is { } establishment
                    ? new EstablishmentReference(establishment.EstablishmentId, establishment.Name)
                    : null,
                body.PatientId,
                body.Status,
                body.HasAccount);
            cache.Set(cacheKey, user, CacheDuration);
            return user;
        }
        catch (HttpRequestException exception)
        {
            throw new DependencyUnavailableException("IAM no está disponible.", exception);
        }
    }

    private sealed record InternalUserBody(
        Guid UserId,
        string Role,
        string FullName,
        EstablishmentBody? Establishment,
        Guid? PatientId,
        string Status,
        bool HasAccount);

    private sealed record EstablishmentBody(Guid EstablishmentId, string Name);
}

/// <summary>POST /internal/v1/credentials/verify (IAM). IAM counts an invalid password as a failed attempt.</summary>
internal sealed class IamCredentialVerifier(HttpClient httpClient) : ICredentialVerifier
{
    public async Task<CredentialVerificationResult> VerifyAsync(Guid accountId, string password, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                "internal/v1/credentials/verify",
                new { accountId, password },
                cancellationToken);
            if (response.StatusCode == HttpStatusCode.Locked)
            {
                return CredentialVerificationResult.Locked;
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new DependencyUnavailableException("IAM no pudo verificar la contraseña.");
            }

            var body = await response.Content.ReadFromJsonAsync<VerifyBody>(cancellationToken);
            return body is { Valid: true } ? CredentialVerificationResult.Valid : CredentialVerificationResult.Invalid;
        }
        catch (HttpRequestException exception)
        {
            throw new DependencyUnavailableException("IAM no está disponible.", exception);
        }
    }

    private sealed record VerifyBody(bool Valid);
}
