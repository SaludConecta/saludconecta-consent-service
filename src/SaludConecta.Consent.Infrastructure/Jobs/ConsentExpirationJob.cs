using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Consents;

namespace SaludConecta.Consent.Infrastructure.Jobs;

public sealed class ConsentExpirationOptions
{
    public const string SectionName = "ConsentExpiration";

    public bool Enabled { get; set; } = true;

    public int IntervalSeconds { get; set; } = 60;

    public int BatchSize { get; set; } = 100;
}

/// <summary>
/// Records ConsentExpired for every ACTIVE consent whose validity ended. Authorization does not depend on this job:
/// an ACTIVE consent past its end is already treated as EXPIRED everywhere.
/// </summary>
internal sealed class ConsentExpirationJob(
    IServiceScopeFactory scopeFactory,
    IOptions<ConsentExpirationOptions> options,
    TimeProvider timeProvider,
    ILogger<ConsentExpirationJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, options.Value.IntervalSeconds)), timeProvider);
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Consent expiration cycle failed");
            }
        }
        while (await WaitAsync(timer, stoppingToken));
    }

    internal async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> due;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            due = await scope.ServiceProvider.GetRequiredService<IConsentReadModel>()
                .ListDueForExpirationAsync(timeProvider.GetUtcNow(), options.Value.BatchSize, cancellationToken);
        }

        var expired = 0;
        foreach (var consentId in due)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<ExpireConsentCommand, bool>>();
                if (await handler.HandleAsync(new ExpireConsentCommand(consentId), cancellationToken))
                {
                    expired++;
                    logger.LogInformation("Consent {ConsentId} expired", consentId);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(exception, "Could not expire consent {ConsentId}", consentId);
            }
        }

        return expired;
    }

    private static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken cancellationToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
