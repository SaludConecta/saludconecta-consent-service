using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SaludConecta.Consent.Application.AccessRequests;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Common;
using SaludConecta.Consent.Application.Consents;
using SaludConecta.Consent.Interfaces.Assemblers;
using SaludConecta.Consent.Interfaces.Resources;
using SaludConecta.Consent.Interfaces.Security;

namespace SaludConecta.Consent.Interfaces.Controllers;

/// <summary>US007/US008: access requests (professional asks, patient decides).</summary>
[ApiController]
[Route("api/v1/access-requests")]
[Tags("Consent")]
[Produces("application/json")]
public sealed class AccessRequestsController : ControllerBase
{
    /// <summary>US007: request access to a patient (PROFESSIONAL).</summary>
    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.Professional)]
    [ProducesResponseType<AccessRequestResource>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<AccessRequestResource>> CreateAsync(
        CreateAccessRequestResource resource,
        [FromServices] ICommandHandler<CreateAccessRequestCommand, AccessRequestView> handler,
        CancellationToken cancellationToken)
    {
        var view = await handler.HandleAsync(
            new CreateAccessRequestCommand(
                User.GetAccountId(),
                User.GetEstablishmentId(),
                resource.PatientId,
                resource.Purpose,
                resource.Scope,
                resource.ValidityHours,
                resource.Justification),
            cancellationToken);
        return Created($"/api/v1/access-requests/{view.RequestId}", ConsentResourceAssembler.ToResource(view));
    }

    /// <summary>US007/US012: requests sent by the professional.</summary>
    [HttpGet]
    [Authorize(Policy = AuthorizationPolicies.Professional)]
    [ProducesResponseType<PageResource<AccessRequestResource>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResource<AccessRequestResource>>> ListAsync(
        [FromQuery] Guid? patientId,
        [FromQuery] string? status,
        [FromQuery] int? page,
        [FromQuery] int? size,
        [FromServices] IQueryHandler<ListProfessionalAccessRequestsQuery, PageView<AccessRequestView>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new ListProfessionalAccessRequestsQuery(User.GetAccountId(), patientId, status, page, size),
            cancellationToken);
        return Ok(ConsentResourceAssembler.ToResource(result, ConsentResourceAssembler.ToResource));
    }

    /// <summary>US007/US008: request detail (its professional or its patient).</summary>
    [HttpGet("{requestId:guid}")]
    [Authorize(Policy = AuthorizationPolicies.ProfessionalOrPatient)]
    [ProducesResponseType<AccessRequestResource>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<AccessRequestResource>> GetAsync(
        Guid requestId,
        [FromServices] IQueryHandler<GetAccessRequestQuery, AccessRequestView> handler,
        CancellationToken cancellationToken)
    {
        var reader = User.IsInRole(Roles.Patient)
            ? new AccessRequestReader(null, User.GetPatientId())
            : new AccessRequestReader(User.GetAccountId(), null);
        var view = await handler.HandleAsync(new GetAccessRequestQuery(requestId, reader), cancellationToken);
        return Ok(ConsentResourceAssembler.ToResource(view));
    }

    /// <summary>US008: the patient authorizes; creates an ACTIVE consent.</summary>
    [HttpPost("{requestId:guid}/grant")]
    [Authorize(Policy = AuthorizationPolicies.Patient)]
    [ProducesResponseType<ConsentResource>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<ConsentResource>> GrantAsync(
        Guid requestId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] GrantRequestResource? resource,
        [FromServices] ICommandHandler<GrantAccessRequestCommand, ConsentView> handler,
        CancellationToken cancellationToken)
    {
        var view = await handler.HandleAsync(
            new GrantAccessRequestCommand(requestId, User.GetPatientId(), resource?.Scope, resource?.ValidityHours),
            cancellationToken);
        return Created($"/api/v1/me/consents/{view.ConsentId}", ConsentResourceAssembler.ToResource(view));
    }

    /// <summary>US008: the patient denies.</summary>
    [HttpPost("{requestId:guid}/deny")]
    [Authorize(Policy = AuthorizationPolicies.Patient)]
    [ProducesResponseType<AccessRequestResource>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<AccessRequestResource>> DenyAsync(
        Guid requestId,
        [FromServices] ICommandHandler<DenyAccessRequestCommand, AccessRequestView> handler,
        CancellationToken cancellationToken)
    {
        var view = await handler.HandleAsync(new DenyAccessRequestCommand(requestId, User.GetPatientId()), cancellationToken);
        return Ok(ConsentResourceAssembler.ToResource(view));
    }
}
