using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Common;
using SaludConecta.Consent.Application.Consents;
using SaludConecta.Consent.Domain.Audit;
using SaludConecta.Consent.Domain.Common;
using SaludConecta.Consent.Domain.Consents;
using SaludConecta.Consent.Domain.Emergency;
using SaludConecta.Consent.Domain.Professionals;
using SaludConecta.Consent.Domain.Shared;

namespace SaludConecta.Consent.Application.Authorization;

public enum AuthorizationDecision
{
    GRANTED,
    DENIED,
}

public enum DenialReason
{
    NO_CONSENT,
    OUT_OF_SCOPE,
    EXPIRED,
    ACCOUNT_INACTIVE,
}

/// <summary>POST /internal/v1/authorizations/check (TS002, TS003, RF-06).</summary>
public sealed record CheckAuthorizationQuery(Guid? ActorId, string? Role, Guid? PatientId, string? Category);

public sealed record AuthorizationDecisionView(
    AuthorizationDecision Decision,
    LegalBasis? LegalBasis,
    Guid? ConsentId,
    Guid? EmergencyAccessId,
    IReadOnlyList<ClinicalCategory> AllowedCategories,
    DateTimeOffset? ValidUntil,
    DenialReason? DenialReason)
{
    public static AuthorizationDecisionView Denied(DenialReason reason, IReadOnlyList<ClinicalCategory>? allowed = null) =>
        new(AuthorizationDecision.DENIED, null, null, null, allowed ?? [], null, reason);
}

/// <summary>
/// C&amp;T is the authorization authority. A professional is granted only the categories of a consent or emergency
/// access in force now; a patient only their own information. Anything else is denied.
/// </summary>
public sealed class CheckAuthorizationQueryHandler(
    IConsentReadModel consents,
    IEmergencyAccessRepository emergencyAccesses,
    IProfessionalDeactivationRepository deactivations,
    IIdentityDirectory directory,
    TimeProvider timeProvider) : IQueryHandler<CheckAuthorizationQuery, AuthorizationDecisionView>
{
    private static readonly IReadOnlyList<ClinicalCategory> AllCategories = Enum.GetValues<ClinicalCategory>();

    public async Task<AuthorizationDecisionView> HandleAsync(CheckAuthorizationQuery query, CancellationToken cancellationToken)
    {
        var errors = new ValidationCollector();
        if (query.ActorId is null || query.ActorId == Guid.Empty)
        {
            errors.Add("actorId", "Indique quién accede.");
        }

        if (string.IsNullOrEmpty(query.Role))
        {
            errors.Add("role", "Indique el rol de quien accede.");
        }

        if (query.PatientId is null || query.PatientId == Guid.Empty)
        {
            errors.Add("patientId", "Indique el paciente.");
        }

        ClinicalCategory category = default;
        if (!EnumName.TryParse(query.Category, out category))
        {
            errors.Add("category", "Categoría no válida.");
        }

        errors.ThrowIfAny();

        var actorId = query.ActorId!.Value;
        var patientId = query.PatientId!.Value;
        return query.Role switch
        {
            "PROFESSIONAL" => await CheckProfessionalAsync(actorId, patientId, category, cancellationToken),
            "PATIENT" => await CheckOwnerAsync(actorId, patientId, cancellationToken),
            _ => AuthorizationDecisionView.Denied(DenialReason.NO_CONSENT),
        };
    }

    private async Task<AuthorizationDecisionView> CheckOwnerAsync(Guid accountId, Guid patientId, CancellationToken cancellationToken)
    {
        var user = await directory.FindUserAsync(accountId, cancellationToken);
        return user is { Role: "PATIENT" } && user.PatientId == patientId
            ? new AuthorizationDecisionView(AuthorizationDecision.GRANTED, LegalBasis.OWNER, null, null, AllCategories, null, null)
            : AuthorizationDecisionView.Denied(DenialReason.NO_CONSENT);
    }

    private async Task<AuthorizationDecisionView> CheckProfessionalAsync(
        Guid professionalId,
        Guid patientId,
        ClinicalCategory category,
        CancellationToken cancellationToken)
    {
        if (await deactivations.IsDeactivatedAsync(professionalId, cancellationToken))
        {
            return AuthorizationDecisionView.Denied(DenialReason.ACCOUNT_INACTIVE);
        }

        var now = timeProvider.GetUtcNow();
        var activeConsents = await consents.ListActiveAsync(professionalId, patientId, now, cancellationToken);
        var consent = activeConsents.Where(c => c.Scope.Contains(category)).MaxBy(c => c.ValidUntil);
        if (consent is not null)
        {
            return new AuthorizationDecisionView(
                AuthorizationDecision.GRANTED,
                LegalBasis.CONSENT,
                consent.ConsentId,
                null,
                consent.Scope.Categories,
                consent.ValidUntil,
                null);
        }

        var activeEmergencies = await emergencyAccesses.ListActiveAsync(professionalId, patientId, now, cancellationToken);
        var emergency = activeEmergencies.Where(e => e.Scope.Contains(category)).MaxBy(e => e.EndsAt);
        if (emergency is not null)
        {
            return new AuthorizationDecisionView(
                AuthorizationDecision.GRANTED,
                LegalBasis.EMERGENCY,
                null,
                emergency.Id,
                emergency.Scope.Categories,
                emergency.EndsAt,
                null);
        }

        if (activeConsents.Count > 0 || activeEmergencies.Count > 0)
        {
            var allowed = activeConsents.SelectMany(c => c.Scope.Categories)
                .Concat(activeEmergencies.SelectMany(e => e.Scope.Categories))
                .Distinct()
                .Order()
                .ToList();
            return AuthorizationDecisionView.Denied(DenialReason.OUT_OF_SCOPE, allowed);
        }

        var latest = (await consents.ListForPairAsync(professionalId, patientId, now, cancellationToken)).FirstOrDefault();
        return AuthorizationDecisionView.Denied(latest?.Status == ConsentStatus.EXPIRED ? DenialReason.EXPIRED : DenialReason.NO_CONSENT);
    }
}
