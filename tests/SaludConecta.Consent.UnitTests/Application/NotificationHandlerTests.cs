using Moq;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Consents;
using SaludConecta.Consent.Application.Notifications;
using SaludConecta.Consent.Application.People;
using SaludConecta.Consent.Domain.Emergency;
using SaludConecta.Consent.Domain.Notifications;
using static SaludConecta.Consent.UnitTests.Domain.ConsentTestData;

namespace SaludConecta.Consent.UnitTests.Application;

public sealed class NotificationHandlerTests
{
    private readonly Mock<INotificationRepository> _notifications = new();
    private readonly Mock<IDeviceRegistrationRepository> _devices = new();
    private readonly Mock<IPushNotificationSender> _push = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IEmergencyAccessRepository> _emergencies = new();
    private readonly List<Notification> _added = [];

    public NotificationHandlerTests()
    {
        _notifications.Setup(n => n.Add(It.IsAny<Notification>())).Callback<Notification>(_added.Add);
        _devices.Setup(d => d.ListTokensForPatientAsync(PatientId, It.IsAny<CancellationToken>())).ReturnsAsync(["token-1"]);
    }

    [Fact]
    public async Task Should_PushToPatientDevices_When_AccessIsRequested()
    {
        var requestId = Guid.NewGuid();
        var handler = new NotifyAccessRequestedCommandHandler(Outlet(), People(), HandlerFixtures.Clock());

        await handler.HandleAsync(new NotifyAccessRequestedCommand(requestId, PatientId, ProfessionalId, EstablishmentId), CancellationToken.None);

        var notification = Assert.Single(_added);
        Assert.Equal(Recipient.Patient(PatientId), notification.Recipient);
        _push.Verify(p => p.SendAsync(
            It.Is<IReadOnlyList<string>>(tokens => tokens.SequenceEqual(new[] { "token-1" })),
            It.Is<PushMessage>(m => m.Data["linkId"] == requestId.ToString()),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Should_NotPush_When_ProfessionalIsNotified()
    {
        var handler = new NotifyConsentDecisionCommandHandler(Outlet(), People(), HandlerFixtures.Clock());

        await handler.HandleAsync(
            new NotifyConsentDecisionCommand(NotificationType.CONSENT_REVOKED, null, Guid.NewGuid(), PatientId, ProfessionalId),
            CancellationToken.None);

        Assert.Equal(Recipient.Account(ProfessionalId), Assert.Single(_added).Recipient);
        _push.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public async Task Should_NotifyOveruse_When_UsesExceedThreshold(int uses, bool expectOveruse)
    {
        var access = EmergencyAccess.Activate(ProfessionalId, EstablishmentId, PatientId, EmergencyReason.OTHER,
            "Paciente inconsciente ingresado por emergencia.", Now);
        _emergencies.Setup(e => e.FindAsync(access.Id, It.IsAny<CancellationToken>())).ReturnsAsync(access);
        _emergencies.Setup(e => e.CountStartedBetweenAsync(ProfessionalId, Now.AddHours(-24), Now, It.IsAny<CancellationToken>())).ReturnsAsync(uses);
        var handler = new NotifyEmergencyAccessCommandHandler(_emergencies.Object, Outlet(), People(), new NotificationSettings(), HandlerFixtures.Clock());

        await handler.HandleAsync(new NotifyEmergencyAccessCommand(access.Id), CancellationToken.None);

        Assert.Contains(_added, n => n.Recipient == Recipient.Patient(PatientId) && n.Type == NotificationType.EMERGENCY_ACCESS);
        Assert.Contains(_added, n => n.Recipient == Recipient.EstablishmentAdmins(EstablishmentId) && n.Type == NotificationType.EMERGENCY_ACCESS);
        Assert.Equal(expectOveruse, _added.Any(n => n.Type == NotificationType.EMERGENCY_OVERUSE));
    }

    [Theory]
    [InlineData("LOW")]
    [InlineData("MEDIUM")]
    public async Task Should_Ignore_When_AlertIsNotHighPriority(string priority)
    {
        var consents = new Mock<IConsentReadModel>();
        var handler = new NotifyHighPriorityAlertCommandHandler(consents.Object, Outlet(), People(), HandlerFixtures.Clock());

        await handler.HandleAsync(new NotifyHighPriorityAlertCommand(Guid.NewGuid(), PatientId, priority), CancellationToken.None);

        Assert.Empty(_added);
        consents.VerifyNoOtherCalls();
    }

    private NotificationOutlet Outlet() => new(_notifications.Object, _devices.Object, _push.Object, _unitOfWork.Object);

    private static PeopleResolver People() => HandlerFixtures.People(HandlerFixtures.Directory());
}
