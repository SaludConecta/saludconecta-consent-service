using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Consents;
using SaludConecta.Consent.Application.People;
using SaludConecta.Consent.Domain.Emergency;
using SaludConecta.Consent.Domain.Notifications;

namespace SaludConecta.Consent.Application.Notifications;

/// <summary>AccessRequestedEvent: the patient is told who asks to see their information (inbox + push).</summary>
public sealed record NotifyAccessRequestedCommand(Guid RequestId, Guid PatientId, Guid ProfessionalId, Guid EstablishmentId);

public sealed class NotifyAccessRequestedCommandHandler(NotificationOutlet outlet, PeopleResolver people, TimeProvider timeProvider)
    : ICommandHandler<NotifyAccessRequestedCommand, Unit>
{
    public async Task<Unit> HandleAsync(NotifyAccessRequestedCommand command, CancellationToken cancellationToken)
    {
        var professional = await people.ProfessionalAsync(command.ProfessionalId, command.EstablishmentId, cancellationToken);
        outlet.Add(Notification.Create(
            Recipient.Patient(command.PatientId),
            NotificationType.ACCESS_REQUESTED,
            "Nueva solicitud de acceso",
            $"{professional.FullName} ({professional.Establishment?.Name ?? PeopleResolver.NotAvailable}) solicita ver su información.",
            NotificationLinkKind.AccessRequest,
            command.RequestId,
            timeProvider.GetUtcNow()));
        await outlet.SaveAndPushAsync(cancellationToken);
        return Unit.Value;
    }
}

/// <summary>ConsentGranted / ConsentDenied / ConsentRevoked: the professional is told in the inbox.</summary>
public sealed record NotifyConsentDecisionCommand(NotificationType Type, Guid? RequestId, Guid? ConsentId, Guid PatientId, Guid ProfessionalId);

public sealed class NotifyConsentDecisionCommandHandler(NotificationOutlet outlet, PeopleResolver people, TimeProvider timeProvider)
    : ICommandHandler<NotifyConsentDecisionCommand, Unit>
{
    public async Task<Unit> HandleAsync(NotifyConsentDecisionCommand command, CancellationToken cancellationToken)
    {
        var patient = (await people.PatientAsync(command.PatientId, cancellationToken)).FullName;
        var (title, message, linkKind, linkId) = command.Type switch
        {
            NotificationType.CONSENT_GRANTED => (
                "Consentimiento otorgado",
                $"{patient} autorizó su solicitud de acceso.",
                NotificationLinkKind.Consent,
                command.ConsentId),
            NotificationType.CONSENT_DENIED => (
                "Solicitud denegada",
                $"{patient} denegó su solicitud de acceso.",
                NotificationLinkKind.AccessRequest,
                command.RequestId),
            NotificationType.CONSENT_REVOKED => (
                "Consentimiento revocado",
                $"{patient} revocó su consentimiento. Ya no puede consultar su información.",
                NotificationLinkKind.Consent,
                command.ConsentId),
            _ => throw new ArgumentOutOfRangeException(nameof(command), command.Type, "Not a consent decision."),
        };
        outlet.Add(Notification.Create(
            Recipient.Account(command.ProfessionalId),
            command.Type,
            title,
            message,
            linkKind,
            linkId,
            timeProvider.GetUtcNow()));
        await outlet.SaveAndPushAsync(cancellationToken);
        return Unit.Value;
    }
}

/// <summary>
/// EmergencyAccessGrantedEvent: the patient (inbox + push) and the administrators of the establishment are told at
/// once; above the configured number of uses in the window the administrators also get EMERGENCY_OVERUSE.
/// </summary>
public sealed record NotifyEmergencyAccessCommand(Guid EmergencyAccessId);

public sealed class NotifyEmergencyAccessCommandHandler(
    IEmergencyAccessRepository emergencyAccesses,
    NotificationOutlet outlet,
    PeopleResolver people,
    NotificationSettings settings,
    TimeProvider timeProvider) : ICommandHandler<NotifyEmergencyAccessCommand, Unit>
{
    public async Task<Unit> HandleAsync(NotifyEmergencyAccessCommand command, CancellationToken cancellationToken)
    {
        var access = await emergencyAccesses.FindAsync(command.EmergencyAccessId, cancellationToken);
        if (access is null)
        {
            // Published only after the access is committed; nothing to notify about an unknown id.
            return Unit.Value;
        }

        var now = timeProvider.GetUtcNow();
        var professional = await people.ProfessionalAsync(access.ProfessionalId, access.EstablishmentId, cancellationToken);
        var patient = await people.PatientAsync(access.PatientId, cancellationToken);
        var establishment = professional.Establishment?.Name ?? PeopleResolver.NotAvailable;

        outlet.Add(Notification.Create(
            Recipient.Patient(access.PatientId),
            NotificationType.EMERGENCY_ACCESS,
            "Acceso de emergencia",
            $"Se accedió a su información por una emergencia en {establishment}.",
            NotificationLinkKind.EmergencyAccess,
            access.Id,
            now));
        outlet.Add(Notification.Create(
            Recipient.EstablishmentAdmins(access.EstablishmentId),
            NotificationType.EMERGENCY_ACCESS,
            "Acceso de emergencia por revisar",
            $"{professional.FullName} activó un acceso de emergencia sobre {patient.FullName}.",
            NotificationLinkKind.EmergencyAccess,
            access.Id,
            now));

        var window = TimeSpan.FromHours(settings.EmergencyOveruseWindowHours);
        var uses = await emergencyAccesses.CountStartedBetweenAsync(
            access.ProfessionalId,
            access.StartsAt - window,
            access.StartsAt,
            cancellationToken);
        if (uses > settings.EmergencyOveruseThreshold)
        {
            outlet.Add(Notification.Create(
                Recipient.EstablishmentAdmins(access.EstablishmentId),
                NotificationType.EMERGENCY_OVERUSE,
                "Uso excesivo del acceso de emergencia",
                $"{professional.FullName} activó {uses} accesos de emergencia en las últimas {settings.EmergencyOveruseWindowHours} horas.",
                NotificationLinkKind.EmergencyAccess,
                access.Id,
                now));
        }

        await outlet.SaveAndPushAsync(cancellationToken);
        return Unit.Value;
    }
}

/// <summary>AlertGeneratedEvent (HIGH only): professionals with a consent in force over the patient.</summary>
public sealed record NotifyHighPriorityAlertCommand(Guid AlertId, Guid PatientId, string? Priority);

public sealed class NotifyHighPriorityAlertCommandHandler(
    IConsentReadModel consents,
    NotificationOutlet outlet,
    PeopleResolver people,
    TimeProvider timeProvider) : ICommandHandler<NotifyHighPriorityAlertCommand, Unit>
{
    public async Task<Unit> HandleAsync(NotifyHighPriorityAlertCommand command, CancellationToken cancellationToken)
    {
        if (command.Priority != "HIGH")
        {
            return Unit.Value;
        }

        var now = timeProvider.GetUtcNow();
        var professionals = await consents.ListProfessionalsWithActiveConsentAsync(command.PatientId, now, cancellationToken);
        if (professionals.Count == 0)
        {
            return Unit.Value;
        }

        var patient = (await people.PatientAsync(command.PatientId, cancellationToken)).FullName;
        foreach (var professionalId in professionals)
        {
            outlet.Add(Notification.Create(
                Recipient.Account(professionalId),
                NotificationType.HIGH_PRIORITY_ALERT,
                "Alerta de prioridad alta",
                $"Hay una alerta de prioridad alta en la información de {patient}.",
                NotificationLinkKind.Alert,
                command.AlertId,
                now));
        }

        await outlet.SaveAndPushAsync(cancellationToken);
        return Unit.Value;
    }
}
