using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Consents;
using SaludConecta.Consent.Domain.Consents;
using SaludConecta.Consent.Domain.Emergency;
using SaludConecta.Consent.Domain.Professionals;

namespace SaludConecta.Consent.Application.Authorization;

public enum PatientAuthorizationStatus
{
    AUTHORIZED,
    PENDING,
    NONE,
    EMERGENCY_ACTIVE,
}

/// <summary>US015: status shown in the patient header of the professional portal.</summary>
public sealed record GetAuthorizationStatusQuery(Guid ProfessionalId, Guid PatientId);

public sealed record AuthorizationStatusView(PatientAuthorizationStatus Status, DateTimeOffset? ValidUntil);

public sealed class GetAuthorizationStatusQueryHandler(
    IConsentReadModel consents,
    IEmergencyAccessRepository emergencyAccesses,
    IAccessRequestRepository requests,
    IProfessionalDeactivationRepository deactivations,
    TimeProvider timeProvider) : IQueryHandler<GetAuthorizationStatusQuery, AuthorizationStatusView>
{
    public async Task<AuthorizationStatusView> HandleAsync(GetAuthorizationStatusQuery query, CancellationToken cancellationToken)
    {
        if (await deactivations.IsDeactivatedAsync(query.ProfessionalId, cancellationToken))
        {
            return new AuthorizationStatusView(PatientAuthorizationStatus.NONE, null);
        }

        var now = timeProvider.GetUtcNow();
        var consent = (await consents.ListActiveAsync(query.ProfessionalId, query.PatientId, now, cancellationToken)).MaxBy(c => c.ValidUntil);
        if (consent is not null)
        {
            return new AuthorizationStatusView(PatientAuthorizationStatus.AUTHORIZED, consent.ValidUntil);
        }

        var emergency = (await emergencyAccesses.ListActiveAsync(query.ProfessionalId, query.PatientId, now, cancellationToken)).MaxBy(e => e.EndsAt);
        if (emergency is not null)
        {
            return new AuthorizationStatusView(PatientAuthorizationStatus.EMERGENCY_ACTIVE, emergency.EndsAt);
        }

        return await requests.ExistsPendingAsync(query.ProfessionalId, query.PatientId, cancellationToken)
            ? new AuthorizationStatusView(PatientAuthorizationStatus.PENDING, null)
            : new AuthorizationStatusView(PatientAuthorizationStatus.NONE, null);
    }
}
