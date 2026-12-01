using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SaludConecta.Consent.Infrastructure.Persistence;

namespace SaludConecta.Consent.Infrastructure.Messaging;

/// <summary>Background worker that publishes pending outbox messages to RabbitMQ (at-least-once).</summary>
internal sealed class OutboxDispatcher(
    IServiceScopeFactory scopeFactory,
    IEventBusPublisher publisher,
    IOptions<OutboxOptions> options,
    TimeProvider timeProvider,
    ILogger<OutboxDispatcher> logger) : BackgroundService
{
    private readonly OutboxOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var published = 0;
            try
            {
                published = await DispatchPendingAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Outbox dispatch cycle failed");
            }

            if (published < _options.BatchSize)
            {
                try
                {
                    await Task.Delay(_options.PollingIntervalMilliseconds, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    internal async Task<int> DispatchPendingAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ConsentDbContext>();
        var pending = await dbContext.OutboxMessages
            .Where(message => message.ProcessedAt == null)
            .OrderBy(message => message.OccurredAt)
            .Take(_options.BatchSize)
            .ToListAsync(cancellationToken);

        var published = 0;
        foreach (var message in pending)
        {
            try
            {
                await publisher.PublishAsync(message, cancellationToken);
                message.ProcessedAt = timeProvider.GetUtcNow();
                message.LastError = null;
                published++;
                logger.LogInformation(
                    "Published {EventType} {EventId} with correlation {CorrelationId}",
                    message.EventType,
                    message.Id,
                    message.CorrelationId);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                message.Attempts++;
                message.LastError = exception.Message.Length > 2000 ? exception.Message[..2000] : exception.Message;
                logger.LogWarning("Could not publish {EventType} {EventId}: {Error}", message.EventType, message.Id, exception.Message);
                break;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return published;
    }
}
