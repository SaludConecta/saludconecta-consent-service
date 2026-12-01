using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaludConecta.Consent.Application.AccessRequests;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Common;
using SaludConecta.Consent.Application.Consents;
using SaludConecta.Consent.Interfaces.Assemblers;
using SaludConecta.Consent.Interfaces.Resources;
using SaludConecta.Consent.Interfaces.Security;

namespace SaludConecta.Consent.Interfaces.Controllers;

/// <summary>US008–US011: the patient's requests and consents (always scoped to the patientId of the token).</summary>
[ApiController]
[Route("api/v1")]
[Authorize(Policy = AuthorizationPolicies.Patient)]
[Tags("Consent")]
[Produces("application/json")]
public sealed class PatientConsentsController : ControllerBase
{
    /// <summary>US008: requests addressed to the patient.</summary>
    [HttpGet("me/access-requests")]
    [ProducesResponseType<PageResource<AccessRequestResource>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResource<AccessRequestResource>>> ListAccessRequestsAsync(
        [FromQuery] string? status,
        [FromQuery] int? page,
        [FromQuery] int? size,
        [FromServices] IQueryHandler<ListPatientAccessRequestsQuery, PageView<AccessRequestView>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ListPatientAccessRequestsQuery(User.GetPatientId(), status, page, size), cancellationToken);
        return Ok(ConsentResourceAssembler.ToResource(result, ConsentResourceAssembler.ToResource));
    }

    /// <summary>US009: the patient's consents, optionally by status.</summary>
    [HttpGet("me/consents")]
    [ProducesResponseType<PageResource<ConsentResource>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResource<ConsentResource>>> ListConsentsAsync(
        [FromQuery] string? status,
        [FromQuery] int? page,
        [FromQuery] int? size,
        [FromServices] IQueryHandler<ListPatientConsentsQuery, PageView<ConsentView>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ListPatientConsentsQuery(User.GetPatientId(), status, page, size), cancellationToken);
        return Ok(ConsentResourceAssembler.ToResource(result, ConsentResourceAssembler.ToResource));
    }

    /// <summary>US009: consent detail.</summary>
    [HttpGet("me/consents/{consentId:guid}")]
    [ProducesResponseType<ConsentResource>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<ConsentResource>> GetConsentAsync(
        Guid consentId,
        [FromServices] IQueryHandler<GetPatientConsentQuery, ConsentView> handler,
        CancellationToken cancellationToken)
    {
        var view = await handler.HandleAsync(new GetPatientConsentQuery(consentId, User.GetPatientId()), cancellationToken);
        return Ok(ConsentResourceAssembler.ToResource(view));
    }

    /// <summary>US011: event history of the consent, in order.</summary>
    [HttpGet("me/consents/{consentId:guid}/history")]
    [ProducesResponseType<IReadOnlyList<ConsentEventResource>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<ConsentEventResource>>> GetHistoryAsync(
        Guid consentId,
        [FromServices] IQueryHandler<GetConsentHistoryQuery, IReadOnlyList<ConsentEventView>> handler,
        CancellationToken cancellationToken)
    {
        var history = await handler.HandleAsync(new GetConsentHistoryQuery(consentId, User.GetPatientId()), cancellationToken);
        return Ok(history.Select(ConsentResourceAssembler.ToResource).ToList());
    }

    /// <summary>US010: revoke. 409 if already revoked or expired (no new event).</summary>
    [HttpPost("consents/{consentId:guid}/revoke")]
    [ProducesResponseType<ConsentResource>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<ConsentResource>> RevokeAsync(
        Guid consentId,
        [FromServices] ICommandHandler<RevokeConsentCommand, ConsentView> handler,
        CancellationToken cancellationToken)
    {
        var view = await handler.HandleAsync(new RevokeConsentCommand(consentId, User.GetPatientId()), cancellationToken);
        return Ok(ConsentResourceAssembler.ToResource(view));
    }
}
