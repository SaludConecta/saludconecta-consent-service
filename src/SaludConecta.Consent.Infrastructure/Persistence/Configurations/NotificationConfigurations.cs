using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SaludConecta.Consent.Domain.Notifications;

namespace SaludConecta.Consent.Infrastructure.Persistence.Configurations;

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications");
        builder.HasKey(notification => notification.Id);
        builder.Property(notification => notification.Id).HasColumnName("notification_id").ValueGeneratedNever();
        builder.Property(notification => notification.RecipientKind).HasConversion<string>().HasMaxLength(30);
        builder.Property(notification => notification.Type).HasConversion<string>().HasMaxLength(30);
        builder.Property(notification => notification.Title).HasMaxLength(Notification.TitleMaxLength);
        builder.Property(notification => notification.Message).HasMaxLength(Notification.MessageMaxLength);
        builder.Property(notification => notification.LinkKind).HasMaxLength(30);
        builder.Ignore(notification => notification.IsRead);
        builder.Ignore(notification => notification.Recipient);
        builder.HasIndex(notification => new { notification.RecipientKind, notification.RecipientId, notification.CreatedAt });
    }
}

internal sealed class DeviceRegistrationConfiguration : IEntityTypeConfiguration<DeviceRegistration>
{
    public void Configure(EntityTypeBuilder<DeviceRegistration> builder)
    {
        builder.ToTable("device_registrations");
        builder.HasKey(registration => registration.Token);
        builder.Property(registration => registration.Token).HasColumnName("device_token").HasMaxLength(DeviceRegistration.TokenMaxLength);
        builder.HasIndex(registration => registration.PatientId);
        builder.HasIndex(registration => registration.AccountId);
    }
}
