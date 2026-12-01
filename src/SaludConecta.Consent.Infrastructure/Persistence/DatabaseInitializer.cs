using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace SaludConecta.Consent.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    /// <summary>Applies pending migrations when enabled.</summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        if (provider.GetRequiredService<IOptions<DatabaseOptions>>().Value.MigrateOnStartup)
        {
            await provider.GetRequiredService<ConsentDbContext>().Database.MigrateAsync(cancellationToken);
        }
    }
}
