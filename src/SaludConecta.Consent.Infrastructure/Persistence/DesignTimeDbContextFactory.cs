using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SaludConecta.Consent.Infrastructure.Persistence;

/// <summary>Used only by `dotnet ef` to build migrations; it never connects to a database.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ConsentDbContext>
{
    public ConsentDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<ConsentDbContext>()
            .UseNpgsql("Host=localhost;Database=consent_db;Username=consent_user;Password=design_time_only")
            .Options);
}
