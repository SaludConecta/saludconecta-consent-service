using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Common;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Application.Integrity;
using SaludConecta.Consent.Application.People;
using SaludConecta.Consent.Domain.Consents;

namespace SaludConecta.Consent.Application.Consents;

/// <summary>US009: consents of the patient, optionally by status.</summary>
public sealed record ListPatientConsentsQuery(Guid PatientId, string? Status, int? Page, int? Size);

/// <summary>US009: one consent of the patient.</summary>
public sealed record GetPatientConsentQuery(Guid ConsentId, Guid PatientId);

/// <summary>US011: event history of a consent (REQUESTED, GRANTED, REVOKED...).</summary>
public sealed record GetConsentHistoryQuery(Guid ConsentId, Guid PatientId);

/// <summary>US010: the patient revokes a consent.</summary>
public sealed record RevokeConsentCommand(Guid ConsentId, Guid PatientId);

/// <summary>Records the end of validity of a consent (expiration job).</summary>
public sealed record ExpireConsentCommand(Guid ConsentId);

public sealed class ListPatientConsentsQueryHandler(IConsentReadModel consents, PeopleResolver people, TimeProvider timeProvider)
    : IQueryHandler<ListPatientConsentsQuery, PageView<ConsentView>>
{
    public async Task<PageView<ConsentView>> HandleAsync(ListPatientConsentsQuery query, CancellationToken cancellationToken)
    {
        var errors = new ValidationCollector();
        var status = errors.OptionalEnum<ConsentStatus>(query.Status, "status", "Estado no válido (ACTIVE, EXPIRED o REVOKED).");
        var page = PageRequest.From(query.Page, query.Size, errors);
        errors.ThrowIfAny();

        var (items, total) = await consents.ListForPatientAsync(query.PatientId, status, timeProvider.GetUtcNow(), page, cancellationToken);
        var views = new List<ConsentView>();
        foreach (var item in items)
        {
            views.Add(await item.ToViewAsync(people, cancellationToken));
        }

        return new PageView<ConsentView>(views, page.Page, page.Size, total);
    }
}

public sealed class GetPatientConsentQueryHandler(IConsentReadModel consents, PeopleResolver people, TimeProvider timeProvider)
    : IQueryHandler<GetPatientConsentQuery, ConsentView>
{
    public async Task<ConsentView> HandleAsync(GetPatientConsentQuery query, CancellationToken cancellationToken)
    {
        var consent = await consents.FindAsync(query.ConsentId, timeProvider.GetUtcNow(), cancellationToken);
        ConsentOwnership.Ensure(consent?.PatientId, query.PatientId);
        return await consent!.ToViewAsync(people, cancellationToken);
    }
}

public sealed class GetConsentHistoryQueryHandler(
    IConsentReadModel consents,
    IConsentEventStore eventStore,
    PeopleResolver people,
    TimeProvider timeProvider) : IQueryHandler<GetConsentHistoryQuery, IReadOnlyList<ConsentEventView>>
{
    public async Task<IReadOnlyList<ConsentEventView>> HandleAsync(GetConsentHistoryQuery query, CancellationToken cancellationToken)
    {
        var consent = await consents.FindAsync(query.ConsentId, timeProvider.GetUtcNow(), cancellationToken);
        ConsentOwnership.Ensure(consent?.PatientId, query.PatientId);

        var stream = await eventStore.LoadStreamAsync(consent!.RequestId, cancellationToken);
        var views = new List<ConsentEventView>();
        foreach (var consentEvent in stream.OrderBy(e => e.Sequence))
        {
            var actor = consentEvent.ActorKind switch
            {
                ActorKind.PROFESSIONAL => await people.ProfessionalAsync(consentEvent.ActorId!.Value, consentEvent.EstablishmentId, cancellationToken),
                ActorKind.PATIENT => await people.PatientAsync(consentEvent.ActorId!.Value, cancellationToken),
                _ => PeopleResolver.System(),
            };
            views.Add(new ConsentEventView(
                consentEvent.EventId,
                consentEvent.Type,
                consentEvent.OccurredAt,
                actor,
                consentEvent.Scope?.Categories,
                consentEvent.ValidUntil));
        }

        return views;
    }
}

public sealed class RevokeConsentCommandHandler(
    IConsentRepository consents,
    IEvidenceRecorder evidence,
    IIntegrationEventOutbox outbox,
    IUnitOfWork unitOfWork,
    PeopleResolver people,
    TimeProvider timeProvider) : ICommandHandler<RevokeConsentCommand, ConsentView>
{
    public async Task<ConsentView> HandleAsync(RevokeConsentCommand command, CancellationToken cancellationToken)
    {
        var consent = await consents.GetAsync(command.ConsentId, cancellationToken);
        ConsentOwnership.Ensure(consent?.PatientId, command.PatientId);

        var now = timeProvider.GetUtcNow();
        var revoked = consent!.Revoke(now);
        ConsentEventPublication.Publish(revoked, evidence, outbox);
        await consents.SaveAsync(consent, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await consent.ToViewAsync(now, people, cancellationToken);
    }
}

public sealed class ExpireConsentCommandHandler(
    IConsentRepository consents,
    IEvidenceRecorder evidence,
    IIntegrationEventOutbox outbox,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<ExpireConsentCommand, bool>
{
    public async Task<bool> HandleAsync(ExpireConsentCommand command, CancellationToken cancellationToken)
    {
        var consent = await consents.GetAsync(command.ConsentId, cancellationToken);
        if (consent?.Expire(timeProvider.GetUtcNow()) is not { } expired)
        {
            return false;
        }

        ConsentEventPublication.Publish(expired, evidence, outbox);
        await consents.SaveAsync(consent, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

internal static class ConsentOwnership
{
    public static void Ensure(Guid? consentPatientId, Guid patientId)
    {
        if (consentPatientId is null)
        {
            throw new NotFoundException("El consentimiento no existe.");
        }

        if (consentPatientId != patientId)
        {
            throw new ForbiddenException("Solo el paciente titular puede ver o modificar este consentimiento.");
        }
    }
}
