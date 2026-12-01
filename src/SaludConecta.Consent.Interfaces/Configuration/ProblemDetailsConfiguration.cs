using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using SaludConecta.Consent.Interfaces.Middleware;

namespace SaludConecta.Consent.Interfaces.Configuration;

public static class ProblemDetailsConfiguration
{
    private static readonly Dictionary<int, string> SpanishTitles = new()
    {
        [StatusCodes.Status400BadRequest] = "Solicitud inválida",
        [StatusCodes.Status401Unauthorized] = "No autenticado",
        [StatusCodes.Status403Forbidden] = "Sin permiso",
        [StatusCodes.Status404NotFound] = "No encontrado",
        [StatusCodes.Status405MethodNotAllowed] = "Método no permitido",
        [StatusCodes.Status409Conflict] = "Conflicto con el estado actual",
        [StatusCodes.Status415UnsupportedMediaType] = "Tipo de contenido no soportado",
        [StatusCodes.Status423Locked] = "Cuenta bloqueada temporalmente",
        [StatusCodes.Status500InternalServerError] = "Error interno",
        [StatusCodes.Status503ServiceUnavailable] = "Servicio no disponible",
    };

    public static IServiceCollection AddProblemDetailsWithCorrelation(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var problem = context.ProblemDetails;
            problem.Type ??= $"https://httpstatuses.io/{problem.Status}";
            if (problem.Status is { } status
                && (problem.Title is null || problem.Title == ReasonPhrases.GetReasonPhrase(status))
                && SpanishTitles.TryGetValue(status, out var title))
            {
                problem.Title = title;
            }

            problem.Instance ??= context.HttpContext.Request.Path;
            if (context.HttpContext.Items.TryGetValue(CorrelationIdMiddleware.HeaderName, out var correlationId))
            {
                problem.Extensions["correlationId"] = correlationId;
            }

            problem.Extensions.Remove("traceId");
        });
        services.AddExceptionHandler<ExceptionToProblemDetailsHandler>();
        return services;
    }

    /// <summary>Validation errors use the JSON (camelCase) field names and the shared title.</summary>
    public static IMvcBuilder ConfigureApiBehavior(this IMvcBuilder builder) =>
        builder
            .AddMvcOptions(options => options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider()))
            .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = context =>
            {
                var factory = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
                var problem = factory.CreateValidationProblemDetails(
                    context.HttpContext,
                    context.ModelState,
                    StatusCodes.Status400BadRequest,
                    "Solicitud inválida",
                    detail: "Uno o más datos no son válidos.");
                return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
            });
}
