using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Common;
using SaludConecta.Consent.Application.Consents;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Application.IntegrationEvents;
using SaludConecta.Consent.Application.Integrity;
using SaludConecta.Consent.Domain.Audit;
using SaludConecta.Consent.Domain.Common;
using SaludConecta.Consent.Domain.Emergency;
using SaludConecta.Consent.Domain.Shared;

namespace SaludConecta.Consent.Application.Audit;

/// <summary>POST /internal/v1/access-records (TS016): records an access before clinical data is delivered.</summary>
public sealed record RecordAccessCommand(
    Guid? ActorId,
    string? Role,
    Guid? PatientId,
    string? Category,
    string? ResourceDescription,
    IReadOnlyList<string>? ResourceIds,
    string? LegalBasis,
    Guid? ConsentId,
    Guid? EmergencyAccessId);

/// <summary>
/// The record, its evidence entry and AccessRecordedEvent are committed together; the caller gets the id only once
/// they are confirmed, and any failure must make the caller reject the clinical query.
/// </summary>
public sealed class RecordAccessCommandHandler(
    IAccessRecordRepository records,
    IConsentReadModel consents,
    IEmergencyAccessRepository emergencyAccesses,
    IIdentityDirectory directory,
    IEvidenceRecorder evidence,
    IIntegrationEventOutbox outbox,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<RecordAccessCommand, Guid>
{
    public async Task<Guid> HandleAsync(RecordAccessCommand command, CancellationToken cancellationToken)
    {
        var errors = new ValidationCollector();
        if (command.ActorId is null || command.ActorId == Guid.Empty)
        {
            errors.Add("actorId", "Indique quién accede.");
        }

        AccessActorRole? role = command.Role switch
        {
            "PROFESSIONAL" => AccessActorRole.PROFESSIONAL,
            "PATIENT" => AccessActorRole.PATIENT,
            _ => null,
        };
        if (role is null)
        {
            errors.Add("role", "Rol no válido (PROFESSIONAL o PATIENT).");
        }

        if (command.PatientId is null || command.PatientId == Guid.Empty)
        {
            errors.Add("patientId", "Indique el paciente.");
        }

        if (!EnumName.TryParse<ClinicalCategory>(command.Category, out var category))
        {
            errors.Add("category", "Categoría no válida.");
        }

        var description = command.ResourceDescription?.Trim();
        if (string.IsNullOrEmpty(description) || description.Length > AccessRecord.ResourceDescriptionMaxLength)
        {
            errors.Add("resourceDescription", $"Describa el recurso consultado (máximo {AccessRecord.ResourceDescriptionMaxLength} caracteres).");
        }

        var resourceIds = command.ResourceIds ?? [];
        if (resourceIds.Count > AccessRecord.MaxResourceIds
            || resourceIds.Any(id => string.IsNullOrWhiteSpace(id) || id.Length > AccessRecord.ResourceIdMaxLength))
        {
            errors.Add("resourceIds", "La lista de identificadores de recursos no es válida.");
        }

        if (!EnumName.TryParse<LegalBasis>(command.LegalBasis, out var legalBasis))
        {
            errors.Add("legalBasis", "Base legal no válida (CONSENT, EMERGENCY u OWNER).");
        }

        errors.ThrowIfAny();

        var actorId = command.ActorId!.Value;
        var patientId = command.PatientId!.Value;
        var now = timeProvider.GetUtcNow();
        var establishmentId = await ResolveEstablishmentAsync(legalBasis, actorId, patientId, command, cancellationToken);

        AccessRecord record;
        try
        {
            record = AccessRecord.Create(
                actorId,
                role!.Value,
                patientId,
                establishmentId,
                category,
                description!,
                resourceIds,
                legalBasis,
                command.ConsentId,
                command.EmergencyAccessId,
                now);
        }
        catch (DomainValidationException exception)
        {
            throw new RequestValidationException(exception.Field, exception.Message);
        }

        records.Add(record);
        evidence.Record(EvidenceContent.For(record));
        outbox.Enqueue(new AccessRecordedEvent(record.Id, record.PatientId, record.ActorId, record.Category.ToString(), record.LegalBasis.ToString()));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return record.Id;
    }

    /// <summary>The legal basis must exist and belong to this actor and patient. Its establishment is recorded.</summary>
    private async Task<Guid?> ResolveEstablishmentAsync(
        LegalBasis legalBasis,
        Guid actorId,
        Guid patientId,
        RecordAccessCommand command,
        CancellationToken cancellationToken)
    {
        switch (legalBasis)
        {
            case LegalBasis.CONSENT:
                var consent = command.ConsentId is { } consentId
                    ? await consents.FindAsync(consentId, timeProvider.GetUtcNow(), cancellationToken)
                    : null;
                if (consent is null || consent.ProfessionalId != actorId || consent.PatientId != patientId)
                {
                    throw new RequestValidationException("consentId", "El consentimiento no corresponde a este profesional y paciente.");
                }

                return consent.EstablishmentId;
            case LegalBasis.EMERGENCY:
                EmergencyAccess? emergency = command.EmergencyAccessId is { } emergencyAccessId
                    ? await emergencyAccesses.FindAsync(emergencyAccessId, cancellationToken)
                    : null;
                if (emergency is null || emergency.ProfessionalId != actorId || emergency.PatientId != patientId)
                {
                    throw new RequestValidationException("emergencyAccessId", "El acceso de emergencia no corresponde a este profesional y paciente.");
                }

                return emergency.EstablishmentId;
            default:
                var owner = await directory.FindUserAsync(actorId, cancellationToken);
                if (owner?.PatientId != patientId)
                {
                    throw new RequestValidationException("actorId", "Solo el paciente titular puede acceder con base legal OWNER.");
                }

                return null;
        }
    }
}
