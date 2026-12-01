using Moq;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Authorization;
using SaludConecta.Consent.Application.Consents;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Domain.Audit;
using SaludConecta.Consent.Domain.Consents;
using SaludConecta.Consent.Domain.Emergency;
using SaludConecta.Consent.Domain.Professionals;
using SaludConecta.Consent.Domain.Shared;
using static SaludConecta.Consent.UnitTests.Domain.ConsentTestData;

namespace SaludConecta.Consent.UnitTests.Application;

public sealed class CheckAuthorizationQueryHandlerTests
{
    private readonly Mock<IConsentReadModel> _consents = new();
    private readonly Mock<IEmergencyAccessRepository> _emergencies = new();
    private readonly Mock<IProfessionalDeactivationRepository> _deactivations = new();
    private readonly Mock<IIdentityDirectory> _directory = new();

    public CheckAuthorizationQueryHandlerTests()
    {
        SetActiveConsents();
        SetActiveEmergencies();
        _consents.Setup(c => c.ListForPairAsync(ProfessionalId, PatientId, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
    }

    [Fact]
    public async Task Should_GrantWithConsentBasis_When_CategoryIsInActiveConsentScope()
    {
        var consent = Consent(ConsentStatus.ACTIVE, ClinicalCategory.ALLERGIES, ClinicalCategory.MEDICATIONS);
        SetActiveConsents(consent);

        var result = await Check("ALLERGIES");

        Assert.Equal(AuthorizationDecision.GRANTED, result.Decision);
        Assert.Equal(LegalBasis.CONSENT, result.LegalBasis);
        Assert.Equal(consent.ConsentId, result.ConsentId);
        Assert.Equal([ClinicalCategory.ALLERGIES, ClinicalCategory.MEDICATIONS], result.AllowedCategories);
        Assert.Equal(consent.ValidUntil, result.ValidUntil);
    }

    [Fact] // TS003 Autorización limitada al alcance
    public async Task Should_DenyOutOfScope_When_CategoryIsNotInConsentScope()
    {
        SetActiveConsents(Consent(ConsentStatus.ACTIVE, ClinicalCategory.ALLERGIES, ClinicalCategory.MEDICATIONS));

        var result = await Check("OBSERVATIONS");

        Assert.Equal(AuthorizationDecision.DENIED, result.Decision);
        Assert.Equal(DenialReason.OUT_OF_SCOPE, result.DenialReason);
        Assert.Null(result.LegalBasis);
    }

    [Fact] // TS003 Consentimiento vencido
    public async Task Should_DenyExpired_When_LatestConsentEnded()
    {
        _consents.Setup(c => c.ListForPairAsync(ProfessionalId, PatientId, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Consent(ConsentStatus.EXPIRED, ClinicalCategory.ALLERGIES)]);

        var result = await Check("ALLERGIES");

        Assert.Equal(DenialReason.EXPIRED, result.DenialReason);
    }

    [Fact]
    public async Task Should_DenyNoConsent_When_LatestConsentWasRevoked()
    {
        _consents.Setup(c => c.ListForPairAsync(ProfessionalId, PatientId, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Consent(ConsentStatus.REVOKED, ClinicalCategory.ALLERGIES)]);

        var result = await Check("ALLERGIES");

        Assert.Equal(DenialReason.NO_CONSENT, result.DenialReason);
    }

    [Fact] // TS003 Profesional desactivado
    public async Task Should_DenyAccountInactive_When_ProfessionalWasDeactivated()
    {
        SetActiveConsents(Consent(ConsentStatus.ACTIVE, ClinicalCategory.ALLERGIES));
        _deactivations.Setup(d => d.IsDeactivatedAsync(ProfessionalId, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await Check("ALLERGIES");

        Assert.Equal(DenialReason.ACCOUNT_INACTIVE, result.DenialReason);
    }

    [Fact]
    public async Task Should_GrantWithEmergencyBasis_When_EmergencyAccessIsActive()
    {
        var emergency = EmergencyAccess.Activate(ProfessionalId, EstablishmentId, PatientId, EmergencyReason.UNCONSCIOUS_PATIENT,
            "Paciente inconsciente ingresado por emergencia.", Now.AddHours(-1));
        SetActiveEmergencies(emergency);

        var result = await Check("MEDICATIONS");

        Assert.Equal(LegalBasis.EMERGENCY, result.LegalBasis);
        Assert.Equal(emergency.Id, result.EmergencyAccessId);
        Assert.Equal(emergency.EndsAt, result.ValidUntil);
    }

    [Fact] // US035 El acceso de emergencia no incluye documentos
    public async Task Should_DenyOutOfScope_When_EmergencyAccessAndDocuments()
    {
        SetActiveEmergencies(EmergencyAccess.Activate(ProfessionalId, EstablishmentId, PatientId, EmergencyReason.UNCONSCIOUS_PATIENT,
            "Paciente inconsciente ingresado por emergencia.", Now.AddHours(-1)));

        var result = await Check("DOCUMENTS");

        Assert.Equal(DenialReason.OUT_OF_SCOPE, result.DenialReason);
    }

    [Fact]
    public async Task Should_GrantOwner_When_PatientReadsOwnInformation()
    {
        var accountId = Guid.NewGuid();
        _directory.Setup(d => d.FindUserAsync(accountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DirectoryUser(accountId, "PATIENT", "Rosa", null, PatientId, "ACTIVE", true));

        var result = await CreateHandler().HandleAsync(new CheckAuthorizationQuery(accountId, "PATIENT", PatientId, "DOCUMENTS"), CancellationToken.None);

        Assert.Equal(LegalBasis.OWNER, result.LegalBasis);
        Assert.Equal(6, result.AllowedCategories.Count);
    }

    [Fact]
    public async Task Should_Deny_When_PatientReadsAnotherPatient()
    {
        var accountId = Guid.NewGuid();
        _directory.Setup(d => d.FindUserAsync(accountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DirectoryUser(accountId, "PATIENT", "Pedro", null, Guid.NewGuid(), "ACTIVE", true));

        var result = await CreateHandler().HandleAsync(new CheckAuthorizationQuery(accountId, "PATIENT", PatientId, "ALLERGIES"), CancellationToken.None);

        Assert.Equal(AuthorizationDecision.DENIED, result.Decision);
    }

    [Fact]
    public async Task Should_Deny_When_RoleIsAdmin()
    {
        var result = await CreateHandler().HandleAsync(new CheckAuthorizationQuery(Guid.NewGuid(), "ADMIN", PatientId, "ALLERGIES"), CancellationToken.None);

        Assert.Equal(AuthorizationDecision.DENIED, result.Decision);
    }

    [Fact]
    public async Task Should_RejectInput_When_CategoryIsUnknown()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() =>
            CreateHandler().HandleAsync(new CheckAuthorizationQuery(ProfessionalId, "PROFESSIONAL", PatientId, "XRAYS"), CancellationToken.None));
    }

    private Task<AuthorizationDecisionView> Check(string category) =>
        CreateHandler().HandleAsync(new CheckAuthorizationQuery(ProfessionalId, "PROFESSIONAL", PatientId, category), CancellationToken.None);

    private static ConsentSummary Consent(ConsentStatus status, params ClinicalCategory[] scope) => new(
        Guid.NewGuid(), Guid.NewGuid(), PatientId, ProfessionalId, EstablishmentId, Purpose.CONSULTATION, Scope.Of(scope),
        Now.AddHours(-1), Now.AddHours(71), status, null);

    private void SetActiveConsents(params ConsentSummary[] consents) =>
        _consents.Setup(c => c.ListActiveAsync(ProfessionalId, PatientId, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync(consents);

    private void SetActiveEmergencies(params EmergencyAccess[] emergencies) =>
        _emergencies.Setup(e => e.ListActiveAsync(ProfessionalId, PatientId, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync(emergencies);

    private CheckAuthorizationQueryHandler CreateHandler() =>
        new(_consents.Object, _emergencies.Object, _deactivations.Object, _directory.Object, HandlerFixtures.Clock());
}
