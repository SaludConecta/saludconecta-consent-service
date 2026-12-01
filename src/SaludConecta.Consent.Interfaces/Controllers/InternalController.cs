using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Audit;
using SaludConecta.Consent.Application.Authorization;
using SaludConecta.Consent.Interfaces.Resources;
using SaludConecta.Consent.Interfaces.Security;

namespace SaludConecta.Consent.Interfaces.Controllers;

/// <summary>
/// Service-to-service endpoints (SERVICE token; never exposed by the gateway). Every clinical query in CI, CCC and
/// A&amp;I first checks authorization here and records the access before delivering any data.
/// </summary>
[ApiController]
[Route("internal/v1")]
[Authorize(Policy = AuthorizationPolicies.Service)]
[Tags("Consent")]
[Produces("application/json")]
public sealed class InternalController : ControllerBase
{
    /// <summary>TS003: GRANTED only for categories of a consent or emergency access in force (or the owner).</summary>
    [HttpPost("authorizations/check")]
    [ProducesResponseType<AuthorizationCheckResponseResource>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    public async Task<ActionResult<AuthorizationCheckResponseResource>> CheckAsync(
        AuthorizationCheckRequestResource resource,
        [FromServices] IQueryHandler<CheckAuthorizationQuery, AuthorizationDecisionView> handler,
        CancellationToken cancellationToken)
    {
        var view = await handler.HandleAsync(
            new CheckAuthorizationQuery(resource.ActorId, resource.Role, resource.PatientId, resource.Category),
            cancellationToken);
        return Ok(new AuthorizationCheckResponseResource(
            view.Decision,
            view.LegalBasis,
            view.ConsentId,
            view.EmergencyAccessId,
            view.AllowedCategories,
            view.ValidUntil,
            view.DenialReason));
    }

    /// <summary>TS016: 201 only when the record and its evidence entry are committed; otherwise reject the query.</summary>
    [HttpPost("access-records")]
    [ProducesResponseType<RecordAccessResponseResource>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<RecordAccessResponseResource>> RecordAccessAsync(
        RecordAccessRequestResource resource,
        [FromServices] ICommandHandler<RecordAccessCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var recordId = await handler.HandleAsync(
            new RecordAccessCommand(
                resource.ActorId,
                resource.Role,
                resource.PatientId,
                resource.Category,
                resource.ResourceDescription,
                resource.ResourceIds,
                resource.LegalBasis,
                resource.ConsentId,
                resource.EmergencyAccessId),
            cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new RecordAccessResponseResource(recordId));
    }
}
