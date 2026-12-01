using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Common;
using SaludConecta.Consent.Application.Consents;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Application.Integrity;
using SaludConecta.Consent.Application.People;
using SaludConecta.Consent.Application.Professionals;
using SaludConecta.Consent.Domain.AccessRequests;
using SaludConecta.Consent.Domain.Common;
using SaludConecta.Consent.Domain.Consents;
using SaludConecta.Consent.Domain.Professionals;
using SaludConecta.Consent.Domain.Shared;

namespace SaludConecta.Consent.Application.AccessRequests;

public sealed record CreateAccessRequestCommand(
    Guid ProfessionalId,
    Guid EstablishmentId,
    Guid? PatientId,
    string? Purpose,
    IReadOnlyList<string>? Scope,
    int? ValidityHours,
    string? Justification);

/// <summary>US007: a professional requests access to a patient's information, with a clinical justification.</summary>
public sealed class CreateAccessRequestCommandHandler(
    IAccessRequestRepository requests,
    IConsentEventStore eventStore,
    IConsentReadModel consents,
    IIdentityDirectory directory,
    IProfessionalDeactivationRepository deactivations,
    IEvidenceRecorder evidence,
    IIntegrationEventOutbox outbox,
    IUnitOfWork unitOfWork,
    PeopleResolver people,
    TimeProvider timeProvider) : ICommandHandler<CreateAccessRequestCommand, AccessRequestView>
{
    public async Task<AccessRequestView> HandleAsync(CreateAccessRequestCommand command, CancellationToken cancellationToken)
    {
        var errors = new ValidationCollector();
        if (command.PatientId is null || command.PatientId == Guid.Empty)
        {
            errors.Add("patientId", "Indique el paciente.");
        }

        Purpose? purpose = null;
        if (string.IsNullOrEmpty(command.Purpose))
        {
            errors.Add("purpose", "Indique la finalidad del acceso (CONSULTATION o REFERRAL).");
        }
        else
        {
            purpose = errors.OptionalEnum<Purpose>(command.Purpose, "purpose", "Finalidad no válida (CONSULTATION o REFERRAL).");
        }

        var scope = ScopeInput.Parse(command.Scope, required: true, errors);
        var hours = Capture(errors, () => Domain.AccessRequests.ValidityHours.Validate(command.ValidityHours));
        var justification = Capture(errors, () => AccessJustification.Create(command.Justification));
        errors.ThrowIfAny();
        await deactivations.EnsureActiveAsync(command.ProfessionalId, cancellationToken);

        var patientId = command.PatientId!.Value;
        if (await directory.FindUserAsync(patientId, cancellationToken) is not { PatientId: not null })
        {
            throw new RequestValidationException("patientId", "El paciente no existe.");
        }

        var now = timeProvider.GetUtcNow();
        if (await requests.ExistsPendingAsync(command.ProfessionalId, patientId, cancellationToken))
        {
            throw new ConflictException("Ya tiene una solicitud pendiente para este paciente.");
        }

        if ((await consents.ListActiveAsync(command.ProfessionalId, patientId, now, cancellationToken)).Count > 0)
        {
            throw new ConflictException("Ya cuenta con un consentimiento vigente para este paciente.");
        }

        var (request, requested) = AccessRequest.Create(
            command.ProfessionalId,
            command.EstablishmentId,
            patientId,
            purpose!.Value,
            scope!,
            hours,
            justification!,
            now);
        requests.Add(request);
        eventStore.Append(requested);
        ConsentEventPublication.Publish(requested, evidence, outbox);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await request.ToViewAsync(people, cancellationToken);
    }

    private static T? Capture<T>(ValidationCollector errors, Func<T> factory)
    {
        try
        {
            return factory();
        }
        catch (DomainValidationException exception)
        {
            errors.Add(exception.Field, exception.Message);
            return default;
        }
    }
}

/// <summary>Parses a list of category names from a request.</summary>
internal static class ScopeInput
{
    public static Scope? Parse(IReadOnlyList<string>? names, bool required, ValidationCollector errors)
    {
        if (names is null || names.Count == 0)
        {
            if (required)
            {
                errors.Add("scope", "Seleccione al menos una categoría de información.");
            }

            return null;
        }

        var categories = new List<ClinicalCategory>();
        foreach (var name in names)
        {
            if (EnumName.TryParse<ClinicalCategory>(name, out var category))
            {
                categories.Add(category);
            }
            else
            {
                errors.Add("scope", $"Categoría no válida: {name}.");
            }
        }

        return categories.Count > 0 ? Scope.Of(categories) : null;
    }
}
