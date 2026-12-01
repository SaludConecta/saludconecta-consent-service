using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SaludConecta.Consent.Domain.Integrity;

namespace SaludConecta.Consent.Infrastructure.Persistence.Configurations;

internal sealed class EvidenceEntryConfiguration : IEntityTypeConfiguration<EvidenceEntry>
{
    public void Configure(EntityTypeBuilder<EvidenceEntry> builder)
    {
        builder.ToTable("evidence_entries");
        builder.HasKey(entry => entry.Id);
        builder.Property(entry => entry.Id).ValueGeneratedNever();
        builder.Property(entry => entry.SubjectType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(entry => entry.ChainKey).HasMaxLength(100).IsRequired();
        builder.Property(entry => entry.ContentHash).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(entry => entry.PreviousHash).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(entry => entry.Signature).HasMaxLength(200).IsRequired();
        builder.Property(entry => entry.SigningKeyId).HasMaxLength(64).IsRequired();
        builder.Ignore(entry => entry.Link);
        builder.HasIndex(entry => new { entry.ChainKey, entry.Sequence }).IsUnique();
        builder.HasIndex(entry => new { entry.SubjectType, entry.SubjectId }).IsUnique();
        builder.HasIndex(entry => entry.CreatedAt);
        builder.HasIndex(entry => entry.AnchorId);
    }
}

internal sealed class AnchorConfiguration : IEntityTypeConfiguration<Domain.Integrity.Anchor>
{
    public void Configure(EntityTypeBuilder<Domain.Integrity.Anchor> builder)
    {
        builder.ToTable("anchors");
        builder.HasKey(anchor => anchor.Id);
        builder.Property(anchor => anchor.Id).HasColumnName("anchor_id").ValueGeneratedNever();
        builder.Property(anchor => anchor.MerkleRoot).HasMaxLength(64);
        builder.Property(anchor => anchor.Salt).HasMaxLength(64);
        builder.Property(anchor => anchor.Root).HasMaxLength(64);
        builder.Property(anchor => anchor.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(anchor => anchor.TransactionHash).HasMaxLength(66);
        builder.Ignore(anchor => anchor.Period);
        builder.HasIndex(anchor => anchor.PeriodId).IsUnique();
    }
}
