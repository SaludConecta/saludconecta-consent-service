using Microsoft.EntityFrameworkCore;
using SaludConecta.Consent.Domain.AccessRequests;
using SaludConecta.Consent.Domain.Audit;
using SaludConecta.Consent.Domain.Consents;
using SaludConecta.Consent.Domain.Emergency;
using SaludConecta.Consent.Domain.Integrity;
using SaludConecta.Consent.Domain.Notifications;
using SaludConecta.Consent.Domain.Professionals;
using SaludConecta.Consent.Infrastructure.Persistence.ReadModels;
using SaludConecta.Consent.Infrastructure.Messaging;

namespace SaludConecta.Consent.Infrastructure.Persistence;

public sealed class ConsentDbContext(DbContextOptions<ConsentDbContext> options) : DbContext(options)
{
    public DbSet<AccessRequest> AccessRequests => Set<AccessRequest>();

    public DbSet<ConsentEvent> ConsentEvents => Set<ConsentEvent>();

    public DbSet<ConsentProjection> Consents => Set<ConsentProjection>();

    public DbSet<EmergencyAccess> EmergencyAccesses => Set<EmergencyAccess>();

    public DbSet<AccessRecord> AccessRecords => Set<AccessRecord>();

    public DbSet<ProfessionalDeactivation> ProfessionalDeactivations => Set<ProfessionalDeactivation>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<DeviceRegistration> DeviceRegistrations => Set<DeviceRegistration>();

    public DbSet<Anchor> Anchors => Set<Anchor>();

    public DbSet<EvidenceEntry> EvidenceEntries => Set<EvidenceEntry>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ConsentDbContext).Assembly);
        modelBuilder.ApplySnakeCaseNames();
    }
}
