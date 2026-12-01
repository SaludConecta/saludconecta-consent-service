namespace SaludConecta.Consent.Infrastructure.Persistence;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>Applies pending EF Core migrations at startup (Development and tests).</summary>
    public bool MigrateOnStartup { get; set; }
}
