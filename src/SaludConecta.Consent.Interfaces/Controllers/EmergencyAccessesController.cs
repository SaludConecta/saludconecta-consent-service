using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Common;
using SaludConecta.Consent.Application.Emergency;
using SaludConecta.Consent.Interfaces.Assemblers;
using SaludConecta.Consent.Interfaces.Resources;
using SaludConecta.Consent.Interfaces.Security;

namespace SaludConecta.Consent.Interfaces.Controllers;

/// <summary>US035 (break-the-glass) and TS021 (review by the administrator).</summary>
[ApiController]
[Route("api/v1/emergency-accesses")]
[Tags("Consent")]
[Produces("application/json")]
public sealed class EmergencyAccessesController : ControllerBase
{
    /// <summary>US035: activate an emergency access. 401 if the re-authentication password is wrong.</summary>
    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.Professional)]
    [ProducesResponseType<EmergencyAccessResource>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status423Locked, "application/problem+json")]
    public async Task<ActionResult<EmergencyAccessResource>> CreateAsync(
        CreateEmergencyAccessResource resource,
        [FromServices] ICommandHandler<CreateEmergencyAccessCommand, EmergencyAccessView> handler,
        CancellationToken cancellationToken)
    {
        var view = await handler.HandleAsync(
            new CreateEmergencyAccessCommand(
                User.GetAccountId(),
                User.GetEstablishmentId(),
                resource.PatientId,
                resource.Reason,
                resource.Justification,
                resource.Password),
            cancellationToken);
        return Created($"/api/v1/emergency-accesses/{view.EmergencyAccessId}", EmergencyAccessResourceAssembler.ToResource(view));
    }

    /// <summary>TS021: emergency accesses of the administrator's establishment.</summary>
    [HttpGet]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType<PageResource<EmergencyAccessResource>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResource<EmergencyAccessResource>>> ListAsync(
        [FromQuery] string? reviewStatus,
        [FromQuery] int? page,
        [FromQuery] int? size,
        [FromServices] IQueryHandler<ListEmergencyAccessesQuery, PageView<EmergencyAccessView>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new ListEmergencyAccessesQuery(User.GetEstablishmentId(), reviewStatus, page, size),
            cancellationToken);
        return Ok(ConsentResourceAssembler.ToResource(result, EmergencyAccessResourceAssembler.ToResource));
    }

    /// <summary>TS021: mark an emergency access as JUSTIFIED or NOT_JUSTIFIED, with an observation.</summary>
    [HttpPost("{emergencyAccessId:guid}/review")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType<EmergencyAccessResource>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<EmergencyAccessResource>> ReviewAsync(
        Guid emergencyAccessId,
        ReviewEmergencyAccessResource resource,
        [FromServices] ICommandHandler<ReviewEmergencyAccessCommand, EmergencyAccessView> handler,
        CancellationToken cancellationToken)
    {
        var view = await handler.HandleAsync(
            new ReviewEmergencyAccessCommand(
                emergencyAccessId,
                User.GetAccountId(),
                User.GetEstablishmentId(),
                resource.Decision,
                resource.Observation),
            cancellationToken);
        return Ok(EmergencyAccessResourceAssembler.ToResource(view));
    }
}
