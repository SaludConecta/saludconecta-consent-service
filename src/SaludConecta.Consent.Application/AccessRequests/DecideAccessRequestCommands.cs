using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Common;
using SaludConecta.Consent.Application.Consents;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Application.Integrity;
using SaludConecta.Consent.Application.People;
using SaludConecta.Consent.Domain.AccessRequests;
using SaludConecta.Consent.Domain.Consents;

namespace SaludConecta.Consent.Application.AccessRequests;

/// <summary>US008: the patient authorizes (optionally reducing scope or validity).</summary>
public sealed record GrantAccessRequestCommand(Guid RequestId, Guid PatientId, IReadOnlyList<string>? Scope, int? ValidityHours);

/// <summary>US008: the patient denies.</summary>
public sealed record DenyAccessRequestCommand(Guid RequestId, Guid PatientId);

public sealed class GrantAccessRequestCommandHandler(
    IAccessRequestRepository requests,
    IConsentRepository consents,
    IEvidenceRecorder evidence,
    IIntegrationEventOutbox outbox,
    IUnitOfWork unitOfWork,
    PeopleResolver people,
    TimeProvider timeProvider) : ICommandHandler<GrantAccessRequestCommand, ConsentView>
{
    public async Task<ConsentView> HandleAsync(GrantAccessRequestCommand command, CancellationToken cancellationToken)
    {
        var errors = new ValidationCollector();
        var reducedScope = ScopeInput.Parse(command.Scope, required: false, errors);
        errors.ThrowIfAny();

        var request = await AccessRequestOwnership.LoadForPatientAsync(requests, command.RequestId, command.PatientId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var consent = request.Grant(reducedScope, command.ValidityHours, now);
        foreach (var consentEvent in consent.PendingEvents)
        {
            ConsentEventPublication.Publish(consentEvent, evidence, outbox);
        }

        await consents.SaveAsync(consent, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await consent.ToViewAsync(now, people, cancellationToken);
    }
}

public sealed class DenyAccessRequestCommandHandler(
    IAccessRequestRepository requests,
    IConsentEventStore eventStore,
    IEvidenceRecorder evidence,
    IIntegrationEventOutbox outbox,
    IUnitOfWork unitOfWork,
    PeopleResolver people,
    TimeProvider timeProvider) : ICommandHandler<DenyAccessRequestCommand, AccessRequestView>
{
    public async Task<AccessRequestView> HandleAsync(DenyAccessRequestCommand command, CancellationToken cancellationToken)
    {
        var request = await AccessRequestOwnership.LoadForPatientAsync(requests, command.RequestId, command.PatientId, cancellationToken);
        var denied = request.Deny(timeProvider.GetUtcNow());
        eventStore.Append(denied);
        ConsentEventPublication.Publish(denied, evidence, outbox);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await request.ToViewAsync(people, cancellationToken);
    }
}

internal static class AccessRequestOwnership
{
    /// <summary>Only the patient the request is addressed to can decide on it.</summary>
    public static async Task<AccessRequest> LoadForPatientAsync(
        IAccessRequestRepository requests,
        Guid requestId,
        Guid patientId,
        CancellationToken cancellationToken)
    {
        var request = await requests.FindAsync(requestId, cancellationToken)
                      ?? throw new NotFoundException("La solicitud no existe.");
        if (!request.IsAddressedTo(patientId))
        {
            throw new ForbiddenException("Solo el paciente titular puede responder esta solicitud.");
        }

        return request;
    }
}
