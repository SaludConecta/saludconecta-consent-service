using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace SaludConecta.Consent.IntegrationTests.Infrastructure;

/// <summary>Temporary queue bound to every routing key of the events exchange.</summary>
public sealed class EventCapture : IAsyncDisposable
{
    private const string Exchange = "saludconecta.events";
    private readonly ConcurrentQueue<JsonElement> _messages = new();
    private IConnection? _connection;
    private IChannel? _channel;

    public static async Task<EventCapture> StartAsync(ConsentApiFactory factory)
    {
        var capture = new EventCapture();
        var connectionFactory = new ConnectionFactory
        {
            HostName = factory.RabbitHost,
            Port = factory.RabbitPort,
            UserName = ConsentApiFactory.RabbitUser,
            Password = ConsentApiFactory.RabbitPassword,
        };
        capture._connection = await connectionFactory.CreateConnectionAsync();
        capture._channel = await capture._connection.CreateChannelAsync();
        await capture._channel.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true);
        var queue = await capture._channel.QueueDeclareAsync(string.Empty, durable: false, exclusive: true, autoDelete: true);
        await capture._channel.QueueBindAsync(queue.QueueName, Exchange, "#");

        var consumer = new AsyncEventingBasicConsumer(capture._channel);
        consumer.ReceivedAsync += (_, delivery) =>
        {
            using var document = JsonDocument.Parse(Encoding.UTF8.GetString(delivery.Body.Span));
            capture._messages.Enqueue(document.RootElement.Clone());
            return Task.CompletedTask;
        };
        await capture._channel.BasicConsumeAsync(queue.QueueName, autoAck: true, consumer);
        return capture;
    }

    /// <summary>Waits for an envelope of the given type whose payload satisfies the predicate.</summary>
    public async Task<JsonElement> WaitForAsync(string eventType, Func<JsonElement, bool> payloadPredicate, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(15));
        while (DateTime.UtcNow < deadline)
        {
            var match = _messages.FirstOrDefault(envelope =>
                envelope.GetProperty("eventType").GetString() == eventType
                && payloadPredicate(envelope.GetProperty("payload")));
            if (match.ValueKind != JsonValueKind.Undefined)
            {
                return match;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException($"No {eventType} was published.");
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
        {
            await _channel.DisposeAsync();
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }
    }
}
