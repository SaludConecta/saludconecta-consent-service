using SaludConecta.Consent.Infrastructure.Messaging;

namespace SaludConecta.Consent.UnitTests.Infrastructure;

public sealed class EventNamingTests
{
    [Theory]
    [InlineData("ConsentGrantedEvent", "consent-granted")]
    [InlineData("AccessRequestedEvent", "access-requested")]
    [InlineData("EmergencyAccessGrantedEvent", "emergency-access-granted")]
    [InlineData("ProfessionalDeactivatedEvent", "professional-deactivated")]
    public void Should_UseKebabCaseWithoutSuffix_When_BuildingRoutingKey(string eventType, string expected)
    {
        Assert.Equal(expected, EventNaming.ToRoutingKey(eventType));
    }

    [Fact]
    public void Should_PrefixServiceName_When_BuildingQueueName()
    {
        Assert.Equal("consent-service.alert-generated", EventNaming.ToQueueName("AlertGeneratedEvent"));
    }
}
