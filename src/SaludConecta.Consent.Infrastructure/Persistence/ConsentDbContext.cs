using Microsoft.EntityFrameworkCore;
using SaludConecta.Consent.Domain.Integrity;
using SaludConecta.Consent.Infrastructure.Messaging;

namespace SaludConecta.Consent.Infrastructure.Persistence;

public sealed class ConsentDbContext(DbContextOptions<ConsentDbContext> options) : DbContext(options)
{
    public DbSet<EvidenceEntry> EvidenceEntries => Set<EvidenceEntry>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ConsentDbContext).Assembly);
        modelBuilder.ApplySnakeCaseNames();
    }
}
