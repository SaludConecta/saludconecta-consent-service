using SaludConecta.Consent.Domain.Common;

namespace SaludConecta.Consent.UnitTests.Domain;

public sealed class TimestampsTests
{
    [Fact]
    public void Should_TruncateToMillisecondsInUtc_When_Normalizing()
    {
        var value = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(-5)).AddTicks(1_234_567);

        var normalized = Timestamps.Normalize(value);

        Assert.Equal(TimeSpan.Zero, normalized.Offset);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 15, 0, 0, 123, TimeSpan.Zero), normalized);
    }

    [Fact]
    public void Should_FormatWithMillisecondsAndZ_When_Canonical()
    {
        var value = new DateTimeOffset(2026, 12, 1, 15, 0, 0, 5, TimeSpan.Zero);

        Assert.Equal("2026-12-01T15:00:00.005Z", Timestamps.ToCanonicalString(value));
    }
}
