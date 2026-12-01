using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace SaludConecta.Consent.Infrastructure.Persistence;

/// <summary>Tells apart "the database is not reachable" (HTTP 503) from programming or constraint errors.</summary>
public static class DatabaseExceptions
{
    public static bool IsUnavailable(Exception exception) => exception switch
    {
        PostgresException => false,
        NpgsqlException => true,
        TimeoutException => true,
        DbUpdateException { InnerException: { } inner } => IsUnavailable(inner),
        InvalidOperationException { InnerException: { } inner } => IsUnavailable(inner),
        _ => false,
    };
}
