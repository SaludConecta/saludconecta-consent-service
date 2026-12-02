using SaludConecta.Consent.Infrastructure.Messaging;

namespace SaludConecta.Consent.UnitTests.Infrastructure;

public sealed class RabbitMqOptionsTests
{
    [Fact]
    public void Should_EnableTlsWithHostAsServerName_When_UseTlsIsTrue()
    {
        var options = new RabbitMqOptions { Host = "broker.example.test", Port = 5671, VirtualHost = "demo", UseTls = true };

        var factory = options.CreateConnectionFactory("consent-service");

        Assert.True(factory.Ssl.Enabled);
        Assert.Equal("broker.example.test", factory.Ssl.ServerName);
        Assert.Equal(5671, factory.Port);
        Assert.Equal("demo", factory.VirtualHost);
        Assert.Equal("consent-service", factory.ClientProvidedName);
    }

    [Fact]
    public void Should_UsePlainAmqp_When_UseTlsIsNotSet()
    {
        var factory = new RabbitMqOptions().CreateConnectionFactory("consent-service");

        Assert.False(factory.Ssl.Enabled);
        Assert.Equal(5672, factory.Port);
    }
}
