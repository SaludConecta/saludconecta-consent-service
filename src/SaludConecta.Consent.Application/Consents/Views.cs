using SaludConecta.Consent.Application.People;
using SaludConecta.Consent.Domain.AccessRequests;
using SaludConecta.Consent.Domain.Consents;
using SaludConecta.Consent.Domain.Shared;

namespace SaludConecta.Consent.Application.Consents;

public sealed record AccessRequestView(
    Guid RequestId,
    PersonSummaryView Patient,
    PersonSummaryView Professional,
    Purpose Purpose,
    IReadOnlyList<ClinicalCategory> Scope,
    int ValidityHours,
    string Justification,
    AccessRequestStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? DecidedAt,
    Guid? ConsentId);

public sealed record ConsentView(
    Guid ConsentId,
    Guid RequestId,
    PersonSummaryView Professional,
    Purpose Purpose,
    IReadOnlyList<ClinicalCategory> Scope,
    DateTimeOffset ValidFrom,
    DateTimeOffset ValidUntil,
    ConsentStatus Status,
    DateTimeOffset? RevokedAt);

public sealed record ConsentEventView(
    Guid EventId,
    ConsentEventType Type,
    DateTimeOffset OccurredAt,
    PersonSummaryView Actor,
    IReadOnlyList<ClinicalCategory>? Scope,
    DateTimeOffset? ValidUntil);

internal static class ConsentViews
{
    public static async Task<AccessRequestView> ToViewAsync(this AccessRequest request, PeopleResolver people, CancellationToken cancellationToken) =>
        new(
            request.Id,
            await people.PatientAsync(request.PatientId, cancellationToken),
            await people.ProfessionalAsync(request.ProfessionalId, request.EstablishmentId, cancellationToken),
            request.Purpose,
            request.Scope.Categories,
            request.ValidityHours,
            request.Justification.Value,
            request.Status,
            request.CreatedAt,
            request.DecidedAt,
            request.ConsentId);

    public static async Task<ConsentView> ToViewAsync(this ConsentSummary consent, PeopleResolver people, CancellationToken cancellationToken) =>
        new(
            consent.ConsentId,
            consent.RequestId,
            await people.ProfessionalAsync(consent.ProfessionalId, consent.EstablishmentId, cancellationToken),
            consent.Purpose,
            consent.Scope.Categories,
            consent.ValidFrom,
            consent.ValidUntil,
            consent.Status,
            consent.RevokedAt);

    public static async Task<ConsentView> ToViewAsync(
        this Domain.Consents.Consent consent,
        DateTimeOffset now,
        PeopleResolver people,
        CancellationToken cancellationToken) =>
        new(
            consent.Id,
            consent.RequestId,
            await people.ProfessionalAsync(consent.ProfessionalId, consent.EstablishmentId, cancellationToken),
            consent.Purpose,
            consent.Scope.Categories,
            consent.ValidFrom,
            consent.ValidUntil,
            consent.StatusAt(now),
            consent.RevokedAt);

    public static async Task<IReadOnlyList<AccessRequestView>> ToViewsAsync(
        this IEnumerable<AccessRequest> requests,
        PeopleResolver people,
        CancellationToken cancellationToken)
    {
        var views = new List<AccessRequestView>();
        foreach (var request in requests)
        {
            views.Add(await request.ToViewAsync(people, cancellationToken));
        }

        return views;
    }
}
