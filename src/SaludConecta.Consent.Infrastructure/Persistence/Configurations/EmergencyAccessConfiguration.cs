using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SaludConecta.Consent.Domain.Emergency;

namespace SaludConecta.Consent.Infrastructure.Persistence.Configurations;

internal sealed class EmergencyAccessConfiguration : IEntityTypeConfiguration<EmergencyAccess>
{
    public void Configure(EntityTypeBuilder<EmergencyAccess> builder)
    {
        builder.ToTable("emergency_accesses");
        builder.HasKey(emergencyAccess => emergencyAccess.Id);
        builder.Property(emergencyAccess => emergencyAccess.Id).HasColumnName("emergency_access_id").ValueGeneratedNever();
        builder.Property(emergencyAccess => emergencyAccess.Reason).HasConversion<string>().HasMaxLength(30);
        builder.Property(emergencyAccess => emergencyAccess.Justification).HasMaxLength(EmergencyAccess.JustificationMaxLength);
        builder.Property(emergencyAccess => emergencyAccess.Scope).HasConversion(ValueConverters.Scope, ValueConverters.ScopeComparer).HasMaxLength(200);
        builder.Property(emergencyAccess => emergencyAccess.ReviewStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(emergencyAccess => emergencyAccess.ReviewObservation).HasMaxLength(EmergencyAccess.ObservationMaxLength);
        builder.HasIndex(emergencyAccess => new { emergencyAccess.ProfessionalId, emergencyAccess.PatientId, emergencyAccess.EndsAt });
        builder.HasIndex(emergencyAccess => new { emergencyAccess.ProfessionalId, emergencyAccess.StartsAt });
        builder.HasIndex(emergencyAccess => new { emergencyAccess.EstablishmentId, emergencyAccess.ReviewStatus });
    }
}
