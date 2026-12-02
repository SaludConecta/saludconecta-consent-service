using RabbitMQ.Client;

namespace SaludConecta.Consent.Infrastructure.Messaging;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string Host { get; set; } = "localhost";

    public int Port { get; set; } = 5672;

    public string Username { get; set; } = "guest";

    public string Password { get; set; } = "guest";

    public string VirtualHost { get; set; } = "/";

    public string Exchange { get; set; } = "saludconecta.events";

    /// <summary>
    /// RabbitMq__UseTls: connect with AMQPS (TLS), as managed brokers such as CloudAMQP require (port 5671).
    /// The server certificate is validated against <see cref="Host"/>.
    /// </summary>
    public bool UseTls { get; set; }

    internal ConnectionFactory CreateConnectionFactory(string clientProvidedName) => new()
    {
        HostName = Host,
        Port = Port,
        UserName = Username,
        Password = Password,
        VirtualHost = VirtualHost,
        ClientProvidedName = clientProvidedName,
        Ssl = new SslOption { Enabled = UseTls, ServerName = Host },
    };
}

public sealed class OutboxOptions
{
    public const string SectionName = "Outbox";

    public bool DispatcherEnabled { get; set; } = true;

    public int PollingIntervalMilliseconds { get; set; } = 1000;

    public int BatchSize { get; set; } = 50;
}
