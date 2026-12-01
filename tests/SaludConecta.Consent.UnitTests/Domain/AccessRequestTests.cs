using SaludConecta.Consent.Domain.AccessRequests;
using SaludConecta.Consent.Domain.Common;
using SaludConecta.Consent.Domain.Consents;
using SaludConecta.Consent.Domain.Shared;
using static SaludConecta.Consent.UnitTests.Domain.ConsentTestData;

namespace SaludConecta.Consent.UnitTests.Domain;

public sealed class AccessRequestTests
{
    [Fact]
    public void Should_BePendingWithRequestedEvent_When_Created()
    {
        var (request, requested) = AccessRequest.Create(
            ProfessionalId, EstablishmentId, PatientId, Purpose.CONSULTATION, Scope.Of(ClinicalCategory.ALLERGIES), 72,
            AccessJustification.Create("Evaluación de alergias antes de prescribir."), Now);

        Assert.Equal(AccessRequestStatus.PENDING, request.Status);
        Assert.Equal(ConsentEventType.REQUESTED, requested.Type);
        Assert.Equal(1, requested.Sequence);
        Assert.Equal(request.Id, requested.RequestId);
        Assert.Equal(ActorKind.PROFESSIONAL, requested.ActorKind);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("corta")]
    public void Should_RejectJustification_When_MissingOrTooShort(string? justification)
    {
        var exception = Assert.Throws<DomainValidationException>(() => AccessJustification.Create(justification));

        Assert.Equal("justification", exception.Field);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(721)]
    public void Should_RejectValidity_When_OutOfRange(int hours)
    {
        Assert.Throws<DomainValidationException>(() => ValidityHours.Validate(hours));
    }

    [Fact]
    public void Should_CreateActiveConsentWithRequestedScopeAndValidity_When_Granted()
    {
        var request = PendingRequest(hours: 72);

        var consent = request.Grant(null, null, Now);

        Assert.Equal(AccessRequestStatus.GRANTED, request.Status);
        Assert.Equal(consent.Id, request.ConsentId);
        Assert.Equal(ConsentStatus.ACTIVE, consent.StatusAt(Now));
        Assert.Equal(request.Scope, consent.Scope);
        Assert.Equal(Now.AddHours(72), consent.ValidUntil);
        var granted = Assert.Single(consent.PendingEvents);
        Assert.Equal(ConsentEventType.GRANTED, granted.Type);
        Assert.Equal(2, granted.Sequence);
    }

    [Fact]
    public void Should_UseReducedScopeAndValidity_When_PatientReducesThem()
    {
        var request = PendingRequest(hours: 72);

        var consent = request.Grant(Scope.Of(ClinicalCategory.ALLERGIES), 24, Now);

        Assert.Equal(Scope.Of(ClinicalCategory.ALLERGIES), consent.Scope);
        Assert.Equal(Now.AddHours(24), consent.ValidUntil);
    }

    [Fact]
    public void Should_Reject_When_PatientExtendsScope()
    {
        var request = PendingRequest(scope: Scope.Of(ClinicalCategory.ALLERGIES));

        var exception = Assert.Throws<DomainValidationException>(() => request.Grant(Scope.Of(ClinicalCategory.DOCUMENTS), null, Now));

        Assert.Equal("scope", exception.Field);
    }

    [Fact]
    public void Should_Reject_When_PatientExtendsValidity()
    {
        var request = PendingRequest(hours: 24);

        var exception = Assert.Throws<DomainValidationException>(() => request.Grant(null, 48, Now));

        Assert.Equal("validityHours", exception.Field);
    }

    [Fact]
    public void Should_BeDeniedWithDeniedEvent_When_PatientDenies()
    {
        var request = PendingRequest();

        var denied = request.Deny(Now);

        Assert.Equal(AccessRequestStatus.DENIED, request.Status);
        Assert.Equal(ConsentEventType.DENIED, denied.Type);
        Assert.Equal(ActorKind.PATIENT, denied.ActorKind);
        Assert.Null(request.ConsentId);
    }

    [Fact]
    public void Should_RejectSecondDecision_When_AlreadyDecided()
    {
        var request = PendingRequest();
        request.Deny(Now);

        Assert.Throws<BusinessRuleViolationException>(() => request.Grant(null, null, Now));
        Assert.Throws<BusinessRuleViolationException>(() => request.Deny(Now));
    }
}
