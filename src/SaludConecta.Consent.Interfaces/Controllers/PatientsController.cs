using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Authorization;
using SaludConecta.Consent.Interfaces.Resources;
using SaludConecta.Consent.Interfaces.Security;

namespace SaludConecta.Consent.Interfaces.Controllers;

[ApiController]
[Route("api/v1/patients")]
[Authorize(Policy = AuthorizationPolicies.Professional)]
[Tags("Consent")]
[Produces("application/json")]
public sealed class PatientsController : ControllerBase
{
    /// <summary>US015: authorization status of the professional over the patient (patient header).</summary>
    [HttpGet("{patientId:guid}/authorization-status")]
    [ProducesResponseType<PatientAuthorizationStatusResource>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PatientAuthorizationStatusResource>> GetAuthorizationStatusAsync(
        Guid patientId,
        [FromServices] IQueryHandler<GetAuthorizationStatusQuery, AuthorizationStatusView> handler,
        CancellationToken cancellationToken)
    {
        var view = await handler.HandleAsync(new GetAuthorizationStatusQuery(User.GetAccountId(), patientId), cancellationToken);
        return Ok(new PatientAuthorizationStatusResource(view.Status, view.ValidUntil));
    }
}
