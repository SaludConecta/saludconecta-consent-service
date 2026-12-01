namespace SaludConecta.Consent.Infrastructure.Observability;

/// <summary>
/// Correlation id of the current flow (HTTP request or consumed event). Backed by an AsyncLocal so it also reaches
/// outgoing HTTP handlers (created in their own scope by IHttpClientFactory) and background consumers.
/// </summary>
public interface ICorrelationContext
{
    string? CorrelationId { get; set; }
}

internal sealed class CorrelationContext : ICorrelationContext
{
    private static readonly AsyncLocal<string?> Current = new();

    public string? CorrelationId
    {
        get => Current.Value;
        set => Current.Value = value;
    }
}
