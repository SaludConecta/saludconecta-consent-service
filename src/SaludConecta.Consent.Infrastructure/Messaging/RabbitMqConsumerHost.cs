using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Infrastructure.Observability;
using SaludConecta.Consent.Infrastructure.Persistence;

namespace SaludConecta.Consent.Infrastructure.Messaging;

public sealed class ConsumerOptions
{
    public const string SectionName = "Consumers";

    public bool Enabled { get; set; } = true;

    /// <summary>Retries before a message goes to its dead-letter queue (events/events.md: 3).</summary>
    public int MaxRetries { get; set; } = 3;

    public int RetryBaseDelayMilliseconds { get; set; } = 500;

    public int ReconnectDelaySeconds { get; set; } = 5;
}

/// <summary>
/// Consumes the subscribed events (queue per event: consent-service.&lt;routing-key&gt;, with &lt;queue&gt;.dlq).
/// Idempotent: the eventId is stored in inbox_messages in the same transaction as the handler's changes.
/// Failures are retried with backoff and then moved to the dead-letter queue.
/// </summary>
internal sealed class RabbitMqConsumerHost(
    IEnumerable<EventSubscription> subscriptions,
    IServiceScopeFactory scopeFactory,
    IOptions<RabbitMqOptions> rabbitOptions,
    IOptions<ConsumerOptions> consumerOptions,
    TimeProvider timeProvider,
    ILogger<RabbitMqConsumerHost> logger) : BackgroundService
{
    internal const string RetryHeader = "x-retry-count";
    private readonly RabbitMqOptions _rabbit = rabbitOptions.Value;
    private readonly ConsumerOptions _options = consumerOptions.Value;
    private readonly IReadOnlyList<EventSubscription> _subscriptions = subscriptions.ToList();
    private IConnection? _connection;
    private IChannel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_subscriptions.Count == 0)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await StartConsumingAsync(stoppingToken);
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Could not start RabbitMQ consumers; retrying in {Seconds} s", _options.ReconnectDelaySeconds);
                await DisposeConnectionAsync();
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(_options.ReconnectDelaySeconds), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        await DisposeConnectionAsync();
    }

    internal async Task ProcessAsync(EventSubscription subscription, EventEnvelope envelope, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var correlation = provider.GetRequiredService<ICorrelationContext>();
        correlation.CorrelationId = envelope.CorrelationId;
        using var logScope = logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = envelope.CorrelationId });

        var dbContext = provider.GetRequiredService<ConsentDbContext>();
        if (await dbContext.InboxMessages.AnyAsync(
                message => message.EventId == envelope.EventId && message.Consumer == subscription.QueueName,
                cancellationToken))
        {
            logger.LogInformation("Skipping duplicate {EventType} {EventId}", envelope.EventType, envelope.EventId);
            return;
        }

        dbContext.InboxMessages.Add(new InboxMessage
        {
            EventId = envelope.EventId,
            Consumer = subscription.QueueName,
            EventType = envelope.EventType,
            ProcessedAt = timeProvider.GetUtcNow(),
        });

        try
        {
            await subscription.Handle(provider, envelope, cancellationToken);
            if (dbContext.ChangeTracker.HasChanges())
            {
                await provider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(cancellationToken);
            }
        }
        catch (ConflictException)
        {
            // Another delivery of the same event was processed concurrently (inbox primary key).
            logger.LogInformation("{EventType} {EventId} was already processed", envelope.EventType, envelope.EventId);
            return;
        }

        logger.LogInformation("Processed {EventType} {EventId} in {Queue}", envelope.EventType, envelope.EventId, subscription.QueueName);
    }

    private async Task StartConsumingAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _rabbit.Host,
            Port = _rabbit.Port,
            UserName = _rabbit.Username,
            Password = _rabbit.Password,
            VirtualHost = _rabbit.VirtualHost,
            ClientProvidedName = EventNaming.Producer + "-consumers",
            AutomaticRecoveryEnabled = true,
        };
        _connection = await factory.CreateConnectionAsync(stoppingToken);
        _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await _channel.BasicQosAsync(0, 10, false, stoppingToken);
        await _channel.ExchangeDeclareAsync(_rabbit.Exchange, ExchangeType.Topic, durable: true, cancellationToken: stoppingToken);

        foreach (var subscription in _subscriptions)
        {
            await _channel.QueueDeclareAsync(subscription.QueueName, durable: true, exclusive: false, autoDelete: false, cancellationToken: stoppingToken);
            await _channel.QueueDeclareAsync(subscription.QueueName + ".dlq", durable: true, exclusive: false, autoDelete: false, cancellationToken: stoppingToken);
            await _channel.QueueBindAsync(subscription.QueueName, _rabbit.Exchange, subscription.RoutingKey, cancellationToken: stoppingToken);

            var consumer = new AsyncEventingBasicConsumer(_channel);
            var current = subscription;
            consumer.ReceivedAsync += (_, delivery) => OnReceivedAsync(current, delivery, stoppingToken);
            await _channel.BasicConsumeAsync(subscription.QueueName, autoAck: false, consumer, stoppingToken);
            logger.LogInformation("Consuming {EventType} from {Queue}", subscription.EventType, subscription.QueueName);
        }
    }

    private async Task OnReceivedAsync(EventSubscription subscription, BasicDeliverEventArgs delivery, CancellationToken stoppingToken)
    {
        var channel = _channel!;
        EventEnvelope? envelope = null;
        try
        {
            envelope = JsonSerializer.Deserialize<EventEnvelope>(delivery.Body.Span, OutboxWriter.SerializerOptions)
                       ?? throw new JsonException("Empty envelope.");
            await ProcessAsync(subscription, envelope, stoppingToken);
            await channel.BasicAckAsync(delivery.DeliveryTag, false, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Not acknowledged: RabbitMQ redelivers it after the restart.
        }
        catch (Exception exception)
        {
            var retries = ReadRetryCount(delivery.BasicProperties);
            var poison = exception is JsonException || envelope is null;
            var target = !poison && retries < _options.MaxRetries ? subscription.QueueName : subscription.QueueName + ".dlq";
            logger.LogWarning(
                "Failed to process {EventType} {EventId} (attempt {Attempt}); sending to {Target}: {Error}",
                envelope?.EventType ?? subscription.EventType,
                envelope?.EventId,
                retries + 1,
                target,
                exception.Message);

            if (target == subscription.QueueName)
            {
                await Task.Delay(_options.RetryBaseDelayMilliseconds * (1 << retries), stoppingToken);
            }

            var properties = new BasicProperties(delivery.BasicProperties)
            {
                Headers = new Dictionary<string, object?>(delivery.BasicProperties.Headers ?? new Dictionary<string, object?>())
                {
                    [RetryHeader] = retries + 1,
                },
            };
            await channel.BasicPublishAsync(string.Empty, target, mandatory: false, properties, delivery.Body, stoppingToken);
            await channel.BasicAckAsync(delivery.DeliveryTag, false, stoppingToken);
        }
    }

    private static int ReadRetryCount(IReadOnlyBasicProperties properties) =>
        properties.Headers?.TryGetValue(RetryHeader, out var value) == true
            ? value switch
            {
                int number => number,
                long number => (int)number,
                byte[] bytes when int.TryParse(Encoding.UTF8.GetString(bytes), out var number) => number,
                _ => 0,
            }
            : 0;

    private async Task DisposeConnectionAsync()
    {
        if (_channel is not null)
        {
            await _channel.DisposeAsync();
            _channel = null;
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }
    }
}
