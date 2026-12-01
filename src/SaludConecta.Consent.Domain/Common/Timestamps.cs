namespace SaludConecta.Consent.Domain.Common;

/// <summary>
/// Every instant stored by this service is UTC with millisecond precision, so it survives the round trip
/// through PostgreSQL (microseconds) unchanged and the evidence hashes can be recomputed.
/// </summary>
public static class Timestamps
{
    public static DateTimeOffset Normalize(DateTimeOffset value)
    {
        var utc = value.ToUniversalTime();
        return new DateTimeOffset(utc.Ticks - (utc.Ticks % TimeSpan.TicksPerMillisecond), TimeSpan.Zero);
    }

    /// <summary>ISO 8601 with milliseconds and "Z", used inside hashed content.</summary>
    public static string ToCanonicalString(DateTimeOffset value) =>
        Normalize(value).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", System.Globalization.CultureInfo.InvariantCulture);
}
