using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Integrity;
using SaludConecta.Consent.Infrastructure.Blockchain;

namespace SaludConecta.Consent.Infrastructure.Jobs;

/// <summary>
/// Daily at Anchoring__RunAtUtc (00:10 UTC): anchors the previous UTC day and retries anchors that could not be
/// published. It also runs once at startup to catch up after downtime.
/// </summary>
internal sealed class BlockchainAnchoringJob(
    IServiceScopeFactory scopeFactory,
    AnchoringOptions options,
    TimeProvider timeProvider,
    ILogger<BlockchainAnchoringJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var runAt = TimeOnly.ParseExact(options.RunAtUtc, "HH:mm", CultureInfo.InvariantCulture);
        while (!stoppingToken.IsCancellationRequested)
        {
            await RunOnceAsync(stoppingToken);
            try
            {
                await Task.Delay(NextRunDelay(timeProvider.GetUtcNow(), runAt), timeProvider, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    internal static TimeSpan NextRunDelay(DateTimeOffset now, TimeOnly runAt)
    {
        var today = new DateTimeOffset(DateOnly.FromDateTime(now.UtcDateTime).ToDateTime(runAt), TimeSpan.Zero);
        var next = now < today ? today : today.AddDays(1);
        return next - now;
    }

    internal async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        var yesterday = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime).AddDays(-1);
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var retried = await scope.ServiceProvider.GetRequiredService<ICommandHandler<RetryUnpublishedAnchorsCommand, int>>()
                .HandleAsync(new RetryUnpublishedAnchorsCommand(), cancellationToken);
            var view = await scope.ServiceProvider.GetRequiredService<ICommandHandler<AnchorPeriodCommand, AnchorView?>>()
                .HandleAsync(new AnchorPeriodCommand(yesterday), cancellationToken);
            logger.LogInformation(
                "Anchoring of {Period}: {Status} ({Leaves} entries); {Retried} earlier anchors republished",
                yesterday,
                view?.Status.ToString() ?? "NOTHING_TO_ANCHOR",
                view?.LeafCount ?? 0,
                retried);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Anchoring of {Period} failed; it will be retried on the next run", yesterday);
        }
    }
}
