using SaludConecta.Consent.Domain.Common;
using SaludConecta.Consent.Domain.Notifications;
using static SaludConecta.Consent.UnitTests.Domain.ConsentTestData;

namespace SaludConecta.Consent.UnitTests.Domain;

public sealed class NotificationTests
{
    [Fact]
    public void Should_KeepFirstReadingTime_When_MarkedReadTwice()
    {
        var notification = Notification.Create(Recipient.Account(ProfessionalId), NotificationType.CONSENT_REVOKED, "Título", "Mensaje", null, null, Now);

        notification.MarkRead(Now.AddMinutes(1));
        notification.MarkRead(Now.AddMinutes(5));

        Assert.True(notification.IsRead);
        Assert.Equal(Now.AddMinutes(1), notification.ReadAt);
    }

    [Fact]
    public void Should_RejectEmptyMessage_When_Created()
    {
        Assert.Throws<DomainValidationException>(() =>
            Notification.Create(Recipient.Patient(PatientId), NotificationType.ACCESS_REQUESTED, "Título", " ", null, null, Now));
    }

    [Fact]
    public void Should_RejectEmptyToken_When_RegisteringDevice()
    {
        var exception = Assert.Throws<DomainValidationException>(() => DeviceRegistration.Register("", Guid.NewGuid(), PatientId, Now));

        Assert.Equal("deviceToken", exception.Field);
    }
}
