using Microsoft.AspNetCore.Mvc;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Integrity;
using SaludConecta.Consent.Interfaces.Assemblers;
using SaludConecta.Consent.Interfaces.Resources;

namespace SaludConecta.Consent.Interfaces.Controllers;

/// <summary>
/// Demo helper (AGENTS.md): runs the anchoring now instead of waiting for 00:10 UTC. Only in Development and not
/// part of the published contract. By default it anchors the current UTC day so the demo can show MATCH_ANCHORED;
/// entries written later that day stay MATCH_PENDING_ANCHOR because the contract accepts one root per day.
/// </summary>
[ApiController]
[Route("dev/anchoring")]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class DevAnchoringController(IWebHostEnvironment environment) : ControllerBase
{
    [HttpPost("run")]
    public async Task<ActionResult<DevAnchorResource>> RunAsync(
        [FromQuery] DateOnly? date,
        [FromServices] ICommandHandler<AnchorPeriodCommand, AnchorView?> handler,
        [FromServices] TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        var period = date ?? DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        var view = await handler.HandleAsync(new AnchorPeriodCommand(period), cancellationToken);
        return view is null ? NoContent() : Ok(AuditResourceAssembler.ToResource(view));
    }
}
