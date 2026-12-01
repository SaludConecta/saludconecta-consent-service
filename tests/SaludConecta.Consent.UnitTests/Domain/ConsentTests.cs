using SaludConecta.Consent.Domain.Common;
using SaludConecta.Consent.Domain.Consents;
using static SaludConecta.Consent.UnitTests.Domain.ConsentTestData;
using ConsentAggregate = SaludConecta.Consent.Domain.Consents.Consent;

namespace SaludConecta.Consent.UnitTests.Domain;

public sealed class ConsentTests
{
    [Fact]
    public void Should_BeRevokedWithEvent_When_PatientRevokesActiveConsent()
    {
        var consent = PendingRequest().Grant(null, null, Now);
        consent.ClearPendingEvents();

        var revoked = consent.Revoke(Now.AddHours(1));

        Assert.Equal(ConsentStatus.REVOKED, consent.Status);
        Assert.Equal(ConsentEventType.REVOKED, revoked.Type);
        Assert.Equal(3, revoked.Sequence);
        Assert.Equal(Now.AddHours(1), consent.RevokedAt);
    }

    [Fact]
    public void Should_RejectWithoutNewEvent_When_RevokedTwice()
    {
        var consent = PendingRequest().Grant(null, null, Now);
        consent.Revoke(Now.AddHours(1));
        var eventsBefore = consent.PendingEvents.Count;

        var exception = Assert.Throws<BusinessRuleViolationException>(() => consent.Revoke(Now.AddHours(2)));

        Assert.Contains("revocado", exception.Message);
        Assert.Equal(eventsBefore, consent.PendingEvents.Count);
    }

    [Fact]
    public void Should_RejectRevocation_When_ValidityEnded()
    {
        var consent = PendingRequest(hours: 1).Grant(null, null, Now);

        Assert.Throws<BusinessRuleViolationException>(() => consent.Revoke(Now.AddHours(2)));
    }

    [Fact]
    public void Should_ReportExpired_When_ValidityEndedEvenWithoutExpiredEvent()
    {
        var consent = PendingRequest(hours: 1).Grant(null, null, Now);

        Assert.Equal(ConsentStatus.ACTIVE, consent.StatusAt(Now.AddMinutes(59)));
        Assert.Equal(ConsentStatus.EXPIRED, consent.StatusAt(Now.AddHours(1)));
        Assert.False(consent.IsActiveAt(Now.AddHours(1)));
    }

    [Fact]
    public void Should_RecordExpiredEventOnlyOnce_When_ValidityEnded()
    {
        var consent = PendingRequest(hours: 1).Grant(null, null, Now);

        Assert.Null(consent.Expire(Now.AddMinutes(30)));
        var expired = consent.Expire(Now.AddHours(1));
        Assert.NotNull(expired);
        Assert.Equal(ActorKind.SYSTEM, expired.ActorKind);
        Assert.Null(consent.Expire(Now.AddHours(2)));
        Assert.Equal(ConsentStatus.EXPIRED, consent.Status);
    }

    [Fact]
    public void Should_RebuildSameState_When_RehydratedFromEvents()
    {
        var request = PendingRequest();
        var consent = request.Grant(null, null, Now);
        consent.Revoke(Now.AddHours(5));

        var rebuilt = ConsentAggregate.Rehydrate(consent.PendingEvents);

        Assert.NotNull(rebuilt);
        Assert.Equal(consent.Id, rebuilt.Id);
        Assert.Equal(consent.Scope, rebuilt.Scope);
        Assert.Equal(consent.ValidUntil, rebuilt.ValidUntil);
        Assert.Equal(ConsentStatus.REVOKED, rebuilt.Status);
        Assert.Equal(3, rebuilt.Version);
        Assert.Empty(rebuilt.PendingEvents);
    }

    [Fact]
    public void Should_ShowConditionsInForce_When_RehydratedAtPastInstant()
    {
        var consent = PendingRequest().Grant(null, null, Now);
        consent.Revoke(Now.AddHours(5));

        var atAccessTime = ConsentAggregate.RehydrateAt(consent.PendingEvents, Now.AddHours(1));

        Assert.NotNull(atAccessTime);
        Assert.Equal(ConsentStatus.ACTIVE, atAccessTime.StatusAt(Now.AddHours(1)));
    }

    [Fact]
    public void Should_ReturnNull_When_StreamHasNoGrant()
    {
        var request = PendingRequest();
        var denied = request.Deny(Now);

        Assert.Null(ConsentAggregate.Rehydrate([denied]));
    }
}
