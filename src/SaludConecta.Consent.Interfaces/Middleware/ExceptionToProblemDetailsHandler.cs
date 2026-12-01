using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Domain.Common;
using SaludConecta.Consent.Infrastructure.Persistence;

namespace SaludConecta.Consent.Interfaces.Middleware;

/// <summary>
/// Translates expected exceptions into ProblemDetails (RFC 9457). Unexpected ones become a generic 500.
/// Details never include clinical data: messages are fixed Spanish texts and logs carry only identifiers.
/// </summary>
public sealed class ExceptionToProblemDetailsHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<ExceptionToProblemDetailsHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = exception switch
        {
            RequestValidationException validation => Validation(validation.Errors),
            DomainValidationException domainValidation => Validation(
                new Dictionary<string, string[]> { [domainValidation.Field] = [domainValidation.Message] }),
            AuthenticationFailedException => Problem(StatusCodes.Status401Unauthorized, "No autenticado", exception.Message),
            ForbiddenException => Problem(StatusCodes.Status403Forbidden, "Sin permiso", exception.Message),
            NotFoundException => Problem(StatusCodes.Status404NotFound, "No encontrado", exception.Message),
            ConflictException or BusinessRuleViolationException =>
                Problem(StatusCodes.Status409Conflict, "Conflicto con el estado actual", exception.Message),
            AccountLockedException => Problem(StatusCodes.Status423Locked, "Cuenta bloqueada temporalmente", exception.Message),
            DependencyUnavailableException => Problem(StatusCodes.Status503ServiceUnavailable, "Servicio no disponible", exception.Message),
            _ when DatabaseExceptions.IsUnavailable(exception) => Problem(
                StatusCodes.Status503ServiceUnavailable,
                "Servicio no disponible",
                "No se pudo confirmar la operación porque el almacenamiento no está disponible."),
            _ => null,
        };

        if (exception is DependencyUnavailableException unavailable)
        {
            logger.LogWarning(unavailable.Cause, "Dependency unavailable processing {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        }
        else if (problem?.Status == StatusCodes.Status503ServiceUnavailable)
        {
            logger.LogError(exception, "Database unavailable processing {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        }

        if (problem is null)
        {
            logger.LogError(exception, "Unhandled exception processing {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
            problem = Problem(StatusCodes.Status500InternalServerError, "Error interno", "Ocurrió un error inesperado. Intente nuevamente.");
        }

        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    private static ValidationProblemDetails Validation(IReadOnlyDictionary<string, string[]> errors) =>
        new(errors.ToDictionary(pair => pair.Key, pair => pair.Value))
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Solicitud inválida",
            Detail = "Uno o más datos no son válidos.",
        };

    private static ProblemDetails Problem(int status, string title, string detail) => new()
    {
        Status = status,
        Title = title,
        Detail = detail,
    };
}
