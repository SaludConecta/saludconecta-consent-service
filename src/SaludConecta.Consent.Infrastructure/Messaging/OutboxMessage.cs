namespace SaludConecta.Consent.Infrastructure.Messaging;

/// <summary>Row of the transactional outbox. <see cref="Content"/> is the full event envelope (JSON).</summary>
public sealed class OutboxMessage
{
    public Guid Id { get; set; }

    public string EventType { get; set; } = string.Empty;

    public string RoutingKey { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public string? CorrelationId { get; set; }

    public DateTimeOffset OccurredAt { get; set; }

    public DateTimeOffset? ProcessedAt { get; set; }

    public int Attempts { get; set; }

    public string? LastError { get; set; }
}

/// <summary>Row of the inbox: an event already processed by one consumer of this service (idempotency).</summary>
public sealed class InboxMessage
{
    public Guid EventId { get; set; }

    public string Consumer { get; set; } = string.Empty;

    public string EventType { get; set; } = string.Empty;

    public DateTimeOffset ProcessedAt { get; set; }
}
