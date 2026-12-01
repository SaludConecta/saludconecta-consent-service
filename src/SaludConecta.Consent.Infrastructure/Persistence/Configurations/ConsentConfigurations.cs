using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SaludConecta.Consent.Domain.AccessRequests;
using SaludConecta.Consent.Domain.Consents;
using SaludConecta.Consent.Infrastructure.Persistence.ReadModels;

namespace SaludConecta.Consent.Infrastructure.Persistence.Configurations;

internal sealed class AccessRequestConfiguration : IEntityTypeConfiguration<AccessRequest>
{
    public void Configure(EntityTypeBuilder<AccessRequest> builder)
    {
        builder.ToTable("access_requests");
        builder.HasKey(request => request.Id);
        builder.Property(request => request.Id).HasColumnName("request_id").ValueGeneratedNever();
        builder.Property(request => request.Purpose).HasConversion<string>().HasMaxLength(20);
        builder.Property(request => request.Scope).HasConversion(ValueConverters.Scope, ValueConverters.ScopeComparer).HasMaxLength(200);
        builder.Property(request => request.Justification).HasConversion(ValueConverters.Justification).HasMaxLength(AccessJustification.MaxLength);
        builder.Property(request => request.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(request => new { request.ProfessionalId, request.PatientId, request.Status });
        builder.HasIndex(request => new { request.PatientId, request.Status });
    }
}

internal sealed class ConsentEventConfiguration : IEntityTypeConfiguration<ConsentEvent>
{
    public void Configure(EntityTypeBuilder<ConsentEvent> builder)
    {
        builder.ToTable("consent_events");
        builder.HasKey(consentEvent => consentEvent.EventId);
        builder.Property(consentEvent => consentEvent.EventId).ValueGeneratedNever();
        builder.Property(consentEvent => consentEvent.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(consentEvent => consentEvent.Purpose).HasConversion<string>().HasMaxLength(20);
        builder.Property(consentEvent => consentEvent.Scope).HasConversion(ValueConverters.OptionalScope, ValueConverters.OptionalScopeComparer).HasMaxLength(200);
        builder.Property(consentEvent => consentEvent.ActorKind).HasConversion<string>().HasMaxLength(20);
        // One writer per position of a stream: a concurrent second decision or revocation fails (409).
        builder.HasIndex(consentEvent => new { consentEvent.RequestId, consentEvent.Sequence }).IsUnique();
        builder.HasIndex(consentEvent => consentEvent.ConsentId);
    }
}

internal sealed class ConsentProjectionConfiguration : IEntityTypeConfiguration<ConsentProjection>
{
    public void Configure(EntityTypeBuilder<ConsentProjection> builder)
    {
        builder.ToTable("consents");
        builder.HasKey(consent => consent.ConsentId);
        builder.Property(consent => consent.ConsentId).ValueGeneratedNever();
        builder.Property(consent => consent.Purpose).HasMaxLength(20);
        builder.Property(consent => consent.Scope).HasMaxLength(200);
        builder.Property(consent => consent.Status).HasMaxLength(20);
        builder.HasIndex(consent => consent.RequestId).IsUnique();
        builder.HasIndex(consent => new { consent.PatientId, consent.Status });
        builder.HasIndex(consent => new { consent.ProfessionalId, consent.PatientId, consent.Status });
        builder.HasIndex(consent => new { consent.Status, consent.ValidUntil });
    }
}
