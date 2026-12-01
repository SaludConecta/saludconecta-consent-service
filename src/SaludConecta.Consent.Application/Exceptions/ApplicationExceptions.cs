namespace SaludConecta.Consent.Application.Exceptions;

/// <summary>Base class for expected failures of a use case. Messages are shown to the user (Spanish).</summary>
public abstract class ApplicationExceptionBase(string message) : Exception(message);

/// <summary>Invalid input (HTTP 400).</summary>
public sealed class RequestValidationException : ApplicationExceptionBase
{
    public RequestValidationException(string field, string message)
        : this(new Dictionary<string, string[]> { [field] = [message] })
    {
    }

    public RequestValidationException(IReadOnlyDictionary<string, string[]> errors)
        : base("Uno o más datos no son válidos.")
    {
        Errors = errors;
    }

    public IReadOnlyDictionary<string, string[]> Errors { get; }
}

/// <summary>Missing or invalid credentials (HTTP 401).</summary>
public sealed class AuthenticationFailedException(string message) : ApplicationExceptionBase(message);

/// <summary>Authenticated but not allowed (HTTP 403).</summary>
public sealed class ForbiddenException(string message) : ApplicationExceptionBase(message);

/// <summary>Resource not found (HTTP 404).</summary>
public sealed class NotFoundException(string message) : ApplicationExceptionBase(message);

/// <summary>Conflict with the current state (HTTP 409).</summary>
public sealed class ConflictException(string message) : ApplicationExceptionBase(message);

/// <summary>Account temporarily locked after too many failed attempts (HTTP 423).</summary>
public sealed class AccountLockedException()
    : ApplicationExceptionBase("Su cuenta está bloqueada temporalmente por intentos fallidos. Intente nuevamente más tarde.");

/// <summary>A dependency (IAM, the audit store, the blockchain node) is not available (HTTP 503).</summary>
public sealed class DependencyUnavailableException(string message, Exception? innerException = null)
    : ApplicationExceptionBase(message)
{
    public Exception? Cause { get; } = innerException;
}
