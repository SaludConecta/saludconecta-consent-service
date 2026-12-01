using SaludConecta.Consent.Application.Common;
using SaludConecta.Consent.Application.Consents;
using SaludConecta.Consent.Application.People;
using SaludConecta.Consent.Interfaces.Resources;

namespace SaludConecta.Consent.Interfaces.Assemblers;

public static class ConsentResourceAssembler
{
    public static PersonSummaryResource ToResource(PersonSummaryView person) => new(
        person.Id,
        person.FullName,
        person.Establishment is { } establishment ? new EstablishmentSummaryResource(establishment.EstablishmentId, establishment.Name) : null,
        person.Profession);

    public static AccessRequestResource ToResource(AccessRequestView view) => new(
        view.RequestId,
        ToResource(view.Patient),
        ToResource(view.Professional),
        view.Purpose,
        view.Scope,
        view.ValidityHours,
        view.Justification,
        view.Status,
        view.CreatedAt,
        view.DecidedAt,
        view.ConsentId);

    public static ConsentResource ToResource(ConsentView view) => new(
        view.ConsentId,
        view.RequestId,
        ToResource(view.Professional),
        view.Purpose,
        view.Scope,
        view.ValidFrom,
        view.ValidUntil,
        view.Status,
        view.RevokedAt);

    public static ConsentEventResource ToResource(ConsentEventView view) => new(
        view.EventId,
        view.Type,
        view.OccurredAt,
        ToResource(view.Actor),
        view.Scope,
        view.ValidUntil);

    public static PageResource<TResource> ToResource<TView, TResource>(PageView<TView> page, Func<TView, TResource> map) =>
        new(page.Items.Select(map).ToList(), page.Page, page.Size, page.Total);
}
