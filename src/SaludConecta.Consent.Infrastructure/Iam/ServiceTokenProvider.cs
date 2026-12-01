using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using SaludConecta.Consent.Application.Exceptions;

namespace SaludConecta.Consent.Infrastructure.Iam;

/// <summary>Obtains and caches the SERVICE token (client credentials) issued by IAM.</summary>
internal interface IServiceTokenProvider
{
    Task<string> GetTokenAsync(CancellationToken cancellationToken);

    void Invalidate();
}

internal sealed class ServiceTokenProvider(
    IHttpClientFactory httpClientFactory,
    IOptions<ServiceClientOptions> options,
    TimeProvider timeProvider) : IServiceTokenProvider, IDisposable
{
    internal const string HttpClientName = "iam-service-tokens";
    private static readonly TimeSpan RenewalMargin = TimeSpan.FromSeconds(30);
    private readonly SemaphoreSlim _lock = new(1, 1);
    private string? _token;
    private DateTimeOffset _expiresAt;

    public async Task<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        if (_token is not null && timeProvider.GetUtcNow() < _expiresAt)
        {
            return _token;
        }

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_token is not null && timeProvider.GetUtcNow() < _expiresAt)
            {
                return _token;
            }

            var client = httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.PostAsJsonAsync(
                "internal/v1/service-tokens",
                new { clientId = options.Value.ClientId, clientSecret = options.Value.ClientSecret },
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new DependencyUnavailableException(
                    $"No se pudo obtener el token de servicio de IAM (HTTP {(int)response.StatusCode}).");
            }

            var body = await response.Content.ReadFromJsonAsync<ServiceTokenBody>(cancellationToken)
                       ?? throw new DependencyUnavailableException("IAM devolvió un token de servicio vacío.");
            _token = body.AccessToken;
            _expiresAt = timeProvider.GetUtcNow().AddSeconds(Math.Max(body.ExpiresIn, 60)) - RenewalMargin;
            return _token;
        }
        catch (HttpRequestException exception)
        {
            throw new DependencyUnavailableException("IAM no está disponible.", exception);
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Invalidate() => _token = null;

    public void Dispose() => _lock.Dispose();

    private sealed record ServiceTokenBody(string AccessToken, int ExpiresIn);
}
