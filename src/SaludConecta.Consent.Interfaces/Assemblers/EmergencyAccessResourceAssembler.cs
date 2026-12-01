using SaludConecta.Consent.Application.Emergency;
using SaludConecta.Consent.Interfaces.Resources;

namespace SaludConecta.Consent.Interfaces.Assemblers;

public static class EmergencyAccessResourceAssembler
{
    public static EmergencyAccessResource ToResource(EmergencyAccessView view) => new(
        view.EmergencyAccessId,
        ConsentResourceAssembler.ToResource(view.Patient),
        ConsentResourceAssembler.ToResource(view.Professional),
        view.Reason,
        view.Justification,
        view.StartsAt,
        view.EndsAt,
        view.Scope,
        view.ReviewStatus,
        view.ReviewedBy is { } reviewer ? ConsentResourceAssembler.ToResource(reviewer) : null,
        view.ReviewObservation);
}
