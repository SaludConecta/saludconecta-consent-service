using Microsoft.Extensions.DependencyInjection;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.IntegrationEvents;
using SaludConecta.Consent.Application.Notifications;
using SaludConecta.Consent.Domain.Notifications;

namespace SaludConecta.Consent.Infrastructure.Messaging;

/// <summary>Notification module (AGENTS.md): it reacts to this service's own events and to AlertGeneratedEvent.</summary>
internal static class NotificationSubscriptions
{
    public static IServiceCollection AddNotificationSubscriptions(this IServiceCollection services)
    {
        services.AddEventSubscription<AccessRequestedEvent>(nameof(AccessRequestedEvent), (provider, payload, _, cancellationToken) =>
            Handle(provider, new NotifyAccessRequestedCommand(payload.RequestId, payload.PatientId, payload.ProfessionalId, payload.EstablishmentId), cancellationToken));
        services.AddEventSubscription<ConsentGrantedEvent>(nameof(ConsentGrantedEvent), (provider, payload, _, cancellationToken) =>
            Handle(provider, new NotifyConsentDecisionCommand(NotificationType.CONSENT_GRANTED, payload.RequestId, payload.ConsentId, payload.PatientId, payload.ProfessionalId), cancellationToken));
        services.AddEventSubscription<ConsentDeniedEvent>(nameof(ConsentDeniedEvent), (provider, payload, _, cancellationToken) =>
            Handle(provider, new NotifyConsentDecisionCommand(NotificationType.CONSENT_DENIED, payload.RequestId, null, payload.PatientId, payload.ProfessionalId), cancellationToken));
        services.AddEventSubscription<ConsentRevokedEvent>(nameof(ConsentRevokedEvent), (provider, payload, _, cancellationToken) =>
            Handle(provider, new NotifyConsentDecisionCommand(NotificationType.CONSENT_REVOKED, null, payload.ConsentId, payload.PatientId, payload.ProfessionalId), cancellationToken));
        services.AddEventSubscription<EmergencyAccessGrantedEvent>(nameof(EmergencyAccessGrantedEvent), (provider, payload, _, cancellationToken) =>
            Handle(provider, new NotifyEmergencyAccessCommand(payload.EmergencyAccessId), cancellationToken));
        services.AddEventSubscription<AlertGeneratedPayload>("AlertGeneratedEvent", (provider, payload, _, cancellationToken) =>
            Handle(provider, new NotifyHighPriorityAlertCommand(payload.AlertId, payload.PatientId, payload.Priority), cancellationToken));
        return services;
    }

    private static Task Handle<TCommand>(IServiceProvider provider, TCommand command, CancellationToken cancellationToken) =>
        provider.GetRequiredService<ICommandHandler<TCommand, Unit>>().HandleAsync(command, cancellationToken);
}
