using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SaludConecta.Consent.Domain.Audit;
using SaludConecta.Consent.Domain.Professionals;

namespace SaludConecta.Consent.Infrastructure.Persistence.Configurations;

internal sealed class AccessRecordConfiguration : IEntityTypeConfiguration<AccessRecord>
{
    public void Configure(EntityTypeBuilder<AccessRecord> builder)
    {
        builder.ToTable("access_records");
        builder.HasKey(record => record.Id);
        builder.Property(record => record.Id).HasColumnName("record_id").ValueGeneratedNever();
        builder.Property(record => record.ActorRole).HasConversion<string>().HasMaxLength(20);
        builder.Property(record => record.Category).HasConversion<string>().HasMaxLength(20);
        builder.Property(record => record.ResourceDescription).HasMaxLength(AccessRecord.ResourceDescriptionMaxLength);
        builder.Property(record => record.ResourceIds)
            .HasColumnType("jsonb")
            .HasConversion(
                ids => JsonSerializer.Serialize(ids, (JsonSerializerOptions?)null),
                json => JsonSerializer.Deserialize<List<string>>(json, (JsonSerializerOptions?)null) ?? new List<string>(),
                new ValueComparer<IReadOnlyList<string>>(
                    (left, right) => left!.SequenceEqual(right!),
                    ids => ids.Aggregate(0, (hash, id) => HashCode.Combine(hash, id.GetHashCode(StringComparison.Ordinal))),
                    ids => ids.ToList()));
        builder.Property(record => record.LegalBasis).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(record => new { record.PatientId, record.AccessedAt });
        builder.HasIndex(record => record.ActorId);
    }
}

internal sealed class ProfessionalDeactivationConfiguration : IEntityTypeConfiguration<ProfessionalDeactivation>
{
    public void Configure(EntityTypeBuilder<ProfessionalDeactivation> builder)
    {
        builder.ToTable("professional_deactivations");
        builder.HasKey(deactivation => deactivation.ProfessionalId);
        builder.Property(deactivation => deactivation.ProfessionalId).ValueGeneratedNever();
    }
}
