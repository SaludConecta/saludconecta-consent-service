using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Common;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Application.IntegrationEvents;
using SaludConecta.Consent.Application.People;
using SaludConecta.Consent.Application.Professionals;
using SaludConecta.Consent.Domain.Common;
using SaludConecta.Consent.Domain.Emergency;
using SaludConecta.Consent.Domain.Professionals;
using SaludConecta.Consent.Domain.Shared;

namespace SaludConecta.Consent.Application.Emergency;

/// <summary>US035: break-the-glass access with re-authentication.</summary>
public sealed record CreateEmergencyAccessCommand(
    Guid ProfessionalId,
    Guid EstablishmentId,
    Guid? PatientId,
    string? Reason,
    string? Justification,
    string? Password);

/// <summary>TS021: emergency accesses of the administrator's establishment.</summary>
public sealed record ListEmergencyAccessesQuery(Guid EstablishmentId, string? ReviewStatus, int? Page, int? Size);

/// <summary>TS021: review by an administrator.</summary>
public sealed record ReviewEmergencyAccessCommand(Guid EmergencyAccessId, Guid AdminId, Guid EstablishmentId, string? Decision, string? Observation);

public sealed record EmergencyAccessView(
    Guid EmergencyAccessId,
    PersonSummaryView Patient,
    PersonSummaryView Professional,
    EmergencyReason Reason,
    string Justification,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    IReadOnlyList<ClinicalCategory> Scope,
    ReviewStatus ReviewStatus,
    PersonSummaryView? ReviewedBy,
    string? ReviewObservation);

public sealed class CreateEmergencyAccessCommandHandler(
    IEmergencyAccessRepository emergencyAccesses,
    IIdentityDirectory directory,
    ICredentialVerifier credentials,
    IProfessionalDeactivationRepository deactivations,
    IIntegrationEventOutbox outbox,
    IUnitOfWork unitOfWork,
    PeopleResolver people,
    TimeProvider timeProvider) : ICommandHandler<CreateEmergencyAccessCommand, EmergencyAccessView>
{
    public async Task<EmergencyAccessView> HandleAsync(CreateEmergencyAccessCommand command, CancellationToken cancellationToken)
    {
        var errors = new ValidationCollector();
        if (command.PatientId is null || command.PatientId == Guid.Empty)
        {
            errors.Add("patientId", "Indique el paciente.");
        }

        EmergencyReason? reason = null;
        if (string.IsNullOrEmpty(command.Reason))
        {
            errors.Add("reason", "Indique el motivo del acceso de emergencia.");
        }
        else
        {
            reason = errors.OptionalEnum<EmergencyReason>(
                command.Reason,
                "reason",
                "Motivo no válido (UNCONSCIOUS_PATIENT, LIFE_THREATENING, UNABLE_TO_CONSENT u OTHER).");
        }

        string? justification = null;
        try
        {
            justification = EmergencyAccess.ValidateJustification(command.Justification);
        }
        catch (DomainValidationException exception)
        {
            errors.Add(exception.Field, exception.Message);
        }

        if (string.IsNullOrEmpty(command.Password))
        {
            errors.Add("password", "Ingrese su contraseña para confirmar el acceso de emergencia.");
        }

        errors.ThrowIfAny();
        await deactivations.EnsureActiveAsync(command.ProfessionalId, cancellationToken);

        var patientId = command.PatientId!.Value;
        // Works for patients without an account too: IAM knows them by patientId.
        if (await directory.FindUserAsync(patientId, cancellationToken) is not { PatientId: not null })
        {
            throw new RequestValidationException("patientId", "El paciente no existe.");
        }

        switch (await credentials.VerifyAsync(command.ProfessionalId, command.Password!, cancellationToken))
        {
            case CredentialVerificationResult.Invalid:
                throw new AuthenticationFailedException("La contraseña no es correcta. No se activó el acceso de emergencia.");
            case CredentialVerificationResult.Locked:
                throw new AccountLockedException();
        }

        var emergencyAccess = EmergencyAccess.Activate(
            command.ProfessionalId,
            command.EstablishmentId,
            patientId,
            reason!.Value,
            justification!,
            timeProvider.GetUtcNow());
        emergencyAccesses.Add(emergencyAccess);
        outbox.Enqueue(new EmergencyAccessGrantedEvent(
            emergencyAccess.Id,
            emergencyAccess.PatientId,
            emergencyAccess.ProfessionalId,
            emergencyAccess.EstablishmentId,
            emergencyAccess.EndsAt,
            emergencyAccess.Scope.ToNames()));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await emergencyAccess.ToViewAsync(people, cancellationToken);
    }
}

public sealed class ListEmergencyAccessesQueryHandler(IEmergencyAccessRepository emergencyAccesses, PeopleResolver people)
    : IQueryHandler<ListEmergencyAccessesQuery, PageView<EmergencyAccessView>>
{
    public async Task<PageView<EmergencyAccessView>> HandleAsync(ListEmergencyAccessesQuery query, CancellationToken cancellationToken)
    {
        var errors = new ValidationCollector();
        var reviewStatus = errors.OptionalEnum<ReviewStatus>(
            query.ReviewStatus,
            "reviewStatus",
            "Estado de revisión no válido (PENDING, JUSTIFIED o NOT_JUSTIFIED).");
        var page = PageRequest.From(query.Page, query.Size, errors);
        errors.ThrowIfAny();

        var (items, total) = await emergencyAccesses.ListByEstablishmentAsync(
            query.EstablishmentId,
            reviewStatus,
            page.Skip,
            page.Size,
            cancellationToken);
        var views = new List<EmergencyAccessView>();
        foreach (var item in items)
        {
            views.Add(await item.ToViewAsync(people, cancellationToken));
        }

        return new PageView<EmergencyAccessView>(views, page.Page, page.Size, total);
    }
}

public sealed class ReviewEmergencyAccessCommandHandler(
    IEmergencyAccessRepository emergencyAccesses,
    IUnitOfWork unitOfWork,
    PeopleResolver people,
    TimeProvider timeProvider) : ICommandHandler<ReviewEmergencyAccessCommand, EmergencyAccessView>
{
    public async Task<EmergencyAccessView> HandleAsync(ReviewEmergencyAccessCommand command, CancellationToken cancellationToken)
    {
        var errors = new ValidationCollector();
        ReviewStatus? decision = null;
        if (string.IsNullOrEmpty(command.Decision))
        {
            errors.Add("decision", "Indique la decisión (JUSTIFIED o NOT_JUSTIFIED).");
        }
        else if (EnumName.TryParse<ReviewStatus>(command.Decision, out var parsed) && parsed != ReviewStatus.PENDING)
        {
            decision = parsed;
        }
        else
        {
            errors.Add("decision", "La decisión debe ser JUSTIFIED o NOT_JUSTIFIED.");
        }

        errors.ThrowIfAny();

        var emergencyAccess = await emergencyAccesses.FindAsync(command.EmergencyAccessId, cancellationToken)
                              ?? throw new NotFoundException("El acceso de emergencia no existe.");
        if (emergencyAccess.EstablishmentId != command.EstablishmentId)
        {
            throw new ForbiddenException("Solo un administrador del establecimiento puede revisar este acceso.");
        }

        emergencyAccess.Review(command.AdminId, decision!.Value, command.Observation, timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await emergencyAccess.ToViewAsync(people, cancellationToken);
    }
}

internal static class EmergencyAccessViews
{
    public static async Task<EmergencyAccessView> ToViewAsync(this EmergencyAccess emergencyAccess, PeopleResolver people, CancellationToken cancellationToken) =>
        new(
            emergencyAccess.Id,
            await people.PatientAsync(emergencyAccess.PatientId, cancellationToken),
            await people.ProfessionalAsync(emergencyAccess.ProfessionalId, emergencyAccess.EstablishmentId, cancellationToken),
            emergencyAccess.Reason,
            emergencyAccess.Justification,
            emergencyAccess.StartsAt,
            emergencyAccess.EndsAt,
            emergencyAccess.Scope.Categories,
            emergencyAccess.ReviewStatus,
            emergencyAccess.ReviewedBy is { } adminId
                ? await people.ProfessionalAsync(adminId, emergencyAccess.EstablishmentId, cancellationToken)
                : null,
            emergencyAccess.ReviewObservation);
}
