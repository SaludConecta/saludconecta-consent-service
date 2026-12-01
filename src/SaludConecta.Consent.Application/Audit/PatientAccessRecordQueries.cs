using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Common;
using SaludConecta.Consent.Application.Consents;
using SaludConecta.Consent.Application.Emergency;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Application.People;
using SaludConecta.Consent.Domain.Audit;
using SaludConecta.Consent.Domain.Consents;
using SaludConecta.Consent.Domain.Emergency;
using SaludConecta.Consent.Domain.Integrity;
using SaludConecta.Consent.Domain.Shared;

namespace SaludConecta.Consent.Application.Audit;

/// <summary>OpenAPI AccessRecord (no clinical content).</summary>
public sealed record AccessRecordView(
    Guid RecordId,
    DateTimeOffset AccessedAt,
    PersonSummaryView Actor,
    EstablishmentReference? Establishment,
    ClinicalCategory Category,
    string ResourceDescription,
    LegalBasis LegalBasis,
    Guid? ConsentId,
    Guid? EmergencyAccessId);

/// <summary>OpenAPI AccessRecordDetail: the conditions that authorized the access, as they were at that moment.</summary>
public sealed record AccessRecordDetailView(AccessRecordView Record, ConsentView? ConsentAtAccessTime, EmergencyAccessView? EmergencyAccess);

/// <summary>US027: who accessed the patient's information. Dates are UTC days, both inclusive.</summary>
public sealed record ListPatientAccessRecordsQuery(Guid PatientId, DateOnly? From, DateOnly? To, Guid? EstablishmentId, int? Page, int? Size);

public sealed class ListPatientAccessRecordsQueryHandler(IAccessRecordRepository records, PeopleResolver people)
    : IQueryHandler<ListPatientAccessRecordsQuery, PageView<AccessRecordView>>
{
    public async Task<PageView<AccessRecordView>> HandleAsync(ListPatientAccessRecordsQuery query, CancellationToken cancellationToken)
    {
        var errors = new ValidationCollector();
        var page = PageRequest.From(query.Page, query.Size, errors);
        if (query.From is { } from && query.To is { } to && from > to)
        {
            errors.Add("from", "La fecha inicial no puede ser posterior a la final.");
        }

        errors.ThrowIfAny();

        var (items, total) = await records.ListForPatientAsync(
            query.PatientId,
            query.From is { } start ? Anchor.BoundsOf(start).Start : null,
            query.To is { } end ? Anchor.BoundsOf(end).End : null,
            query.EstablishmentId,
            page.Skip,
            page.Size,
            cancellationToken);
        var views = new List<AccessRecordView>();
        foreach (var item in items)
        {
            views.Add(await item.ToViewAsync(people, cancellationToken));
        }

        return new PageView<AccessRecordView>(views, page.Page, page.Size, total);
    }
}

/// <summary>US028: detail of one access, with the consent (or emergency access) that allowed it.</summary>
public sealed record GetPatientAccessRecordQuery(Guid PatientId, Guid RecordId);

public sealed class GetPatientAccessRecordQueryHandler(
    IAccessRecordRepository records,
    IConsentReadModel consents,
    IConsentEventStore consentEvents,
    IEmergencyAccessRepository emergencyAccesses,
    PeopleResolver people,
    TimeProvider timeProvider) : IQueryHandler<GetPatientAccessRecordQuery, AccessRecordDetailView>
{
    public async Task<AccessRecordDetailView> HandleAsync(GetPatientAccessRecordQuery query, CancellationToken cancellationToken)
    {
        var record = await records.FindAsync(query.RecordId, cancellationToken)
                     ?? throw new NotFoundException("El registro de acceso no existe.");
        if (record.PatientId != query.PatientId)
        {
            throw new ForbiddenException("Solo puede ver los accesos a su propia información.");
        }

        ConsentView? consentView = null;
        if (record.ConsentId is { } consentId
            && await consents.FindAsync(consentId, timeProvider.GetUtcNow(), cancellationToken) is { } summary)
        {
            var stream = await consentEvents.LoadStreamAsync(summary.RequestId, cancellationToken);
            if (Domain.Consents.Consent.RehydrateAt(stream, record.AccessedAt) is { } atAccessTime)
            {
                consentView = await atAccessTime.ToViewAsync(record.AccessedAt, people, cancellationToken);
            }
        }

        EmergencyAccessView? emergencyView = null;
        if (record.EmergencyAccessId is { } emergencyAccessId
            && await emergencyAccesses.FindAsync(emergencyAccessId, cancellationToken) is { } emergencyAccess)
        {
            emergencyView = await emergencyAccess.ToViewAsync(people, cancellationToken);
        }

        return new AccessRecordDetailView(await record.ToViewAsync(people, cancellationToken), consentView, emergencyView);
    }
}

internal static class AccessRecordViews
{
    public static async Task<AccessRecordView> ToViewAsync(this AccessRecord record, PeopleResolver people, CancellationToken cancellationToken)
    {
        PersonSummaryView actor;
        EstablishmentReference? establishment = null;
        if (record.ActorRole == AccessActorRole.PATIENT)
        {
            actor = await people.PatientAsync(record.PatientId, cancellationToken);
        }
        else
        {
            actor = await people.ProfessionalAsync(record.ActorId, record.EstablishmentId, cancellationToken);
            // The establishment of the access, not the one the professional works in today.
            establishment = record.EstablishmentId is { } id
                ? actor.Establishment?.EstablishmentId == id ? actor.Establishment : new EstablishmentReference(id, PeopleResolver.NotAvailable)
                : null;
        }

        return new AccessRecordView(
            record.Id,
            record.AccessedAt,
            actor,
            establishment,
            record.Category,
            record.ResourceDescription,
            record.LegalBasis,
            record.ConsentId,
            record.EmergencyAccessId);
    }
}
