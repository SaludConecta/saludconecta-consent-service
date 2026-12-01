using System.Text;
using System.Text.Json;
using RabbitMQ.Client;

namespace SaludConecta.Consent.IntegrationTests.Infrastructure;

/// <summary>Publishes an event like another service would (common envelope, topic exchange).</summary>
public static class EventPublisher
{
    public static async Task<Guid> PublishAsync(this ConsentApiFactory factory, string eventType, string routingKey, object payload, Guid? eventId = null)
    {
        var id = eventId ?? Guid.NewGuid();
        var envelope = new
        {
            eventId = id,
            eventType,
            version = 1,
            occurredAt = DateTimeOffset.UtcNow,
            correlationId = Guid.NewGuid().ToString(),
            producer = "test",
            payload,
        };
        var connectionFactory = new ConnectionFactory
        {
            HostName = factory.RabbitHost,
            Port = factory.RabbitPort,
            UserName = ConsentApiFactory.RabbitUser,
            Password = ConsentApiFactory.RabbitPassword,
        };
        await using var connection = await connectionFactory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        await channel.ExchangeDeclareAsync("saludconecta.events", ExchangeType.Topic, durable: true);
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(envelope, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        await channel.BasicPublishAsync("saludconecta.events", routingKey, mandatory: false, new BasicProperties { ContentType = "application/json" }, body);
        return id;
    }

    /// <summary>Polls until the condition holds (eventual consistency of consumers).</summary>
    public static async Task EventuallyAsync(Func<Task<bool>> condition, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(15));
        while (DateTime.UtcNow < deadline)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException("The condition was not met in time.");
    }
}
