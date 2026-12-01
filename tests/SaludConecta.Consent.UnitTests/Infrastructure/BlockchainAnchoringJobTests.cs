using SaludConecta.Consent.Infrastructure.Jobs;

namespace SaludConecta.Consent.UnitTests.Infrastructure;

public sealed class BlockchainAnchoringJobTests
{
    [Theory]
    [InlineData("2026-12-01T00:00:00Z", 10)]
    [InlineData("2026-12-01T00:10:00Z", 24 * 60)]
    [InlineData("2026-12-01T15:00:00Z", 9 * 60 + 10)]
    public void Should_WaitUntilNextRunAt0010Utc_When_Scheduling(string now, int expectedMinutes)
    {
        var delay = BlockchainAnchoringJob.NextRunDelay(DateTimeOffset.Parse(now, System.Globalization.CultureInfo.InvariantCulture), new TimeOnly(0, 10));

        Assert.Equal(TimeSpan.FromMinutes(expectedMinutes), delay);
    }
}
