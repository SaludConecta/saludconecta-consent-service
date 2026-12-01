namespace SaludConecta.Consent.Domain.Common;

/// <summary>Base exception for domain rule violations. Messages are shown to the user (Spanish).</summary>
public abstract class DomainException(string message) : Exception(message);

/// <summary>An input value does not satisfy a domain invariant (mapped to HTTP 400).</summary>
public sealed class DomainValidationException(string field, string message) : DomainException(message)
{
    public string Field { get; } = field;
}

/// <summary>An operation is not allowed in the current state of the aggregate (mapped to HTTP 409).</summary>
public sealed class BusinessRuleViolationException(string message) : DomainException(message);
