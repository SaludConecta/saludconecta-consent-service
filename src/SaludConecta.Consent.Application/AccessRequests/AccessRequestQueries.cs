using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Common;
using SaludConecta.Consent.Application.Consents;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Application.People;
using SaludConecta.Consent.Domain.AccessRequests;
using SaludConecta.Consent.Domain.Consents;

namespace SaludConecta.Consent.Application.AccessRequests;

/// <summary>US007/US012: requests sent by the professional.</summary>
public sealed record ListProfessionalAccessRequestsQuery(Guid ProfessionalId, Guid? PatientId, string? Status, int? Page, int? Size);

/// <summary>US008: requests addressed to the patient.</summary>
public sealed record ListPatientAccessRequestsQuery(Guid PatientId, string? Status, int? Page, int? Size);

/// <summary>Who asks for a request: its professional or its patient.</summary>
public sealed record AccessRequestReader(Guid? ProfessionalId, Guid? PatientId);

public sealed record GetAccessRequestQuery(Guid RequestId, AccessRequestReader Reader);

public sealed class ListProfessionalAccessRequestsQueryHandler(IAccessRequestQueries queries, PeopleResolver people)
    : IQueryHandler<ListProfessionalAccessRequestsQuery, PageView<AccessRequestView>>
{
    public async Task<PageView<AccessRequestView>> HandleAsync(ListProfessionalAccessRequestsQuery query, CancellationToken cancellationToken)
    {
        var errors = new ValidationCollector();
        var status = errors.OptionalEnum<AccessRequestStatus>(query.Status, "status", "Estado no válido (PENDING, GRANTED, DENIED o EXPIRED).");
        var page = PageRequest.From(query.Page, query.Size, errors);
        errors.ThrowIfAny();

        var (items, total) = await queries.ListByProfessionalAsync(query.ProfessionalId, query.PatientId, status, page, cancellationToken);
        return new PageView<AccessRequestView>(await items.ToViewsAsync(people, cancellationToken), page.Page, page.Size, total);
    }
}

public sealed class ListPatientAccessRequestsQueryHandler(IAccessRequestQueries queries, PeopleResolver people)
    : IQueryHandler<ListPatientAccessRequestsQuery, PageView<AccessRequestView>>
{
    public async Task<PageView<AccessRequestView>> HandleAsync(ListPatientAccessRequestsQuery query, CancellationToken cancellationToken)
    {
        var errors = new ValidationCollector();
        var status = errors.OptionalEnum<AccessRequestStatus>(query.Status, "status", "Estado no válido (PENDING, GRANTED, DENIED o EXPIRED).");
        var page = PageRequest.From(query.Page, query.Size, errors);
        errors.ThrowIfAny();

        var (items, total) = await queries.ListByPatientAsync(query.PatientId, status, page, cancellationToken);
        return new PageView<AccessRequestView>(await items.ToViewsAsync(people, cancellationToken), page.Page, page.Size, total);
    }
}

public sealed class GetAccessRequestQueryHandler(IAccessRequestRepository requests, PeopleResolver people)
    : IQueryHandler<GetAccessRequestQuery, AccessRequestView>
{
    public async Task<AccessRequestView> HandleAsync(GetAccessRequestQuery query, CancellationToken cancellationToken)
    {
        var request = await requests.FindAsync(query.RequestId, cancellationToken)
                      ?? throw new NotFoundException("La solicitud no existe.");
        var allowed = (query.Reader.ProfessionalId is { } professionalId && request.ProfessionalId == professionalId)
                      || (query.Reader.PatientId is { } patientId && request.IsAddressedTo(patientId));
        if (!allowed)
        {
            throw new ForbiddenException("No tiene permiso para ver esta solicitud.");
        }

        return await request.ToViewAsync(people, cancellationToken);
    }
}
