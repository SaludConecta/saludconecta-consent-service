using Moq;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Emergency;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Application.IntegrationEvents;
using SaludConecta.Consent.Domain.Emergency;
using SaludConecta.Consent.Domain.Professionals;
using static SaludConecta.Consent.UnitTests.Domain.ConsentTestData;

namespace SaludConecta.Consent.UnitTests.Application;

public sealed class CreateEmergencyAccessCommandHandlerTests
{
    private readonly Mock<IEmergencyAccessRepository> _emergencyAccesses = new();
    private readonly Mock<ICredentialVerifier> _credentials = new();
    private readonly Mock<IProfessionalDeactivationRepository> _deactivations = new();
    private readonly TransactionSpy _transaction = new();

    [Fact]
    public async Task Should_ActivateAndPublishEvent_When_PasswordIsCorrect()
    {
        SetCredentials(CredentialVerificationResult.Valid);

        var view = await CreateHandler().HandleAsync(Command(), CancellationToken.None);

        Assert.Equal(ReviewStatus.PENDING, view.ReviewStatus);
        Assert.Equal(view.StartsAt.AddHours(24), view.EndsAt);
        _emergencyAccesses.Verify(r => r.Add(It.IsAny<EmergencyAccess>()), Times.Once);
        var granted = Assert.IsType<EmergencyAccessGrantedEvent>(Assert.Single(_transaction.Events));
        Assert.Equal(4, granted.Scope.Count);
    }

    [Fact]
    public async Task Should_RejectWithoutRecording_When_PasswordIsWrong()
    {
        SetCredentials(CredentialVerificationResult.Invalid);

        await Assert.ThrowsAsync<AuthenticationFailedException>(() => CreateHandler().HandleAsync(Command(), CancellationToken.None));

        _emergencyAccesses.Verify(r => r.Add(It.IsAny<EmergencyAccess>()), Times.Never);
        Assert.Empty(_transaction.Events);
        _transaction.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Should_ReportLocked_When_IamLockedTheAccount()
    {
        SetCredentials(CredentialVerificationResult.Locked);

        await Assert.ThrowsAsync<AccountLockedException>(() => CreateHandler().HandleAsync(Command(), CancellationToken.None));
        _emergencyAccesses.Verify(r => r.Add(It.IsAny<EmergencyAccess>()), Times.Never);
    }

    [Fact]
    public async Task Should_NotCallIam_When_InputIsInvalid()
    {
        var exception = await Assert.ThrowsAsync<RequestValidationException>(() =>
            CreateHandler().HandleAsync(Command() with { Reason = null, Password = "" }, CancellationToken.None));

        Assert.Contains("reason", exception.Errors.Keys);
        Assert.Contains("password", exception.Errors.Keys);
        _credentials.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Should_ForbidWithoutCallingIam_When_ProfessionalIsDeactivated()
    {
        _deactivations.Setup(d => d.IsDeactivatedAsync(ProfessionalId, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await Assert.ThrowsAsync<ForbiddenException>(() => CreateHandler().HandleAsync(Command(), CancellationToken.None));
        _credentials.VerifyNoOtherCalls();
    }

    private static CreateEmergencyAccessCommand Command() => new(
        ProfessionalId,
        EstablishmentId,
        PatientId,
        "UNCONSCIOUS_PATIENT",
        "Paciente inconsciente ingresado por emergencia, sin acompañantes.",
        "Demo1234!");

    private void SetCredentials(CredentialVerificationResult result) =>
        _credentials.Setup(c => c.VerifyAsync(ProfessionalId, "Demo1234!", It.IsAny<CancellationToken>())).ReturnsAsync(result);

    private CreateEmergencyAccessCommandHandler CreateHandler()
    {
        var directory = HandlerFixtures.Directory();
        return new CreateEmergencyAccessCommandHandler(
            _emergencyAccesses.Object,
            directory.Object,
            _credentials.Object,
            _deactivations.Object,
            _transaction,
            _transaction.UnitOfWork.Object,
            HandlerFixtures.People(directory),
            HandlerFixtures.Clock());
    }
}
