using System.Net;
using System.Net.Http.Headers;
using SaludConecta.Consent.Infrastructure.Observability;

namespace SaludConecta.Consent.Infrastructure.Iam;

/// <summary>Adds the SERVICE token; on 401 renews it once (the cached token may have expired or been rotated).</summary>
internal sealed class ServiceAuthenticationHandler(IServiceTokenProvider tokenProvider) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await tokenProvider.GetTokenAsync(cancellationToken));
        var response = await base.SendAsync(request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized)
        {
            return response;
        }

        // Request bodies of this client are JSON content objects, which serialize again on a second send.
        response.Dispose();
        tokenProvider.Invalidate();
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await tokenProvider.GetTokenAsync(cancellationToken));
        return await base.SendAsync(request, cancellationToken);
    }
}

/// <summary>Propagates X-Correlation-Id to the called service.</summary>
internal sealed class CorrelationPropagationHandler(ICorrelationContext correlationContext) : DelegatingHandler
{
    public const string HeaderName = "X-Correlation-Id";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (correlationContext.CorrelationId is { } correlationId && !request.Headers.Contains(HeaderName))
        {
            request.Headers.Add(HeaderName, correlationId);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
