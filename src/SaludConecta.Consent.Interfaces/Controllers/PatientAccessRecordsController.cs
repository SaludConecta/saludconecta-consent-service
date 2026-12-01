using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Audit;
using SaludConecta.Consent.Application.Common;
using SaludConecta.Consent.Application.Integrity;
using SaludConecta.Consent.Domain.Integrity;
using SaludConecta.Consent.Interfaces.Assemblers;
using SaludConecta.Consent.Interfaces.Resources;
using SaludConecta.Consent.Interfaces.Security;

namespace SaludConecta.Consent.Interfaces.Controllers;

/// <summary>US027–US029: who accessed the patient's information, and verification of the evidence.</summary>
[ApiController]
[Route("api/v1/me")]
[Authorize(Policy = AuthorizationPolicies.Patient)]
[Tags("Consent")]
[Produces("application/json")]
public sealed class PatientAccessRecordsController : ControllerBase
{
    [HttpGet("access-records")]
    [ProducesResponseType<PageResource<AccessRecordResource>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResource<AccessRecordResource>>> ListAsync(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] Guid? establishmentId,
        [FromQuery] int? page,
        [FromQuery] int? size,
        [FromServices] IQueryHandler<ListPatientAccessRecordsQuery, PageView<AccessRecordView>> handler,
        CancellationToken cancellationToken)
    {
        var view = await handler.HandleAsync(
            new ListPatientAccessRecordsQuery(User.GetPatientId(), from, to, establishmentId, page, size),
            cancellationToken);
        return Ok(ConsentResourceAssembler.ToResource(view, AuditResourceAssembler.ToResource));
    }

    [HttpGet("access-records/{recordId:guid}")]
    [ProducesResponseType<AccessRecordDetailResource>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<AccessRecordDetailResource>> GetAsync(
        Guid recordId,
        [FromServices] IQueryHandler<GetPatientAccessRecordQuery, AccessRecordDetailView> handler,
        CancellationToken cancellationToken) =>
        Ok(AuditResourceAssembler.ToResource(await handler.HandleAsync(new GetPatientAccessRecordQuery(User.GetPatientId(), recordId), cancellationToken)));

    [HttpPost("access-records/{recordId:guid}/verify")]
    [ProducesResponseType<VerificationResultResource>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<ActionResult<VerificationResultResource>> VerifyAccessRecordAsync(
        Guid recordId,
        [FromServices] IQueryHandler<VerifyEvidenceQuery, VerificationView> handler,
        CancellationToken cancellationToken) =>
        VerifyAsync(handler, EvidenceSubjectType.ACCESS_RECORD, recordId, cancellationToken);

    [HttpPost("consent-events/{eventId:guid}/verify")]
    [ProducesResponseType<VerificationResultResource>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<ActionResult<VerificationResultResource>> VerifyConsentEventAsync(
        Guid eventId,
        [FromServices] IQueryHandler<VerifyEvidenceQuery, VerificationView> handler,
        CancellationToken cancellationToken) =>
        VerifyAsync(handler, EvidenceSubjectType.CONSENT_EVENT, eventId, cancellationToken);

    private async Task<ActionResult<VerificationResultResource>> VerifyAsync(
        IQueryHandler<VerifyEvidenceQuery, VerificationView> handler,
        EvidenceSubjectType subjectType,
        Guid subjectId,
        CancellationToken cancellationToken) =>
        Ok(AuditResourceAssembler.ToResource(
            await handler.HandleAsync(new VerifyEvidenceQuery(User.GetPatientId(), subjectType, subjectId), cancellationToken)));
}
