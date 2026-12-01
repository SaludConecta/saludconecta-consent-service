using Moq;
using SaludConecta.Consent.Application.AccessRequests;
using SaludConecta.Consent.Application.Consents;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Application.IntegrationEvents;
using SaludConecta.Consent.Domain.AccessRequests;
using SaludConecta.Consent.Domain.Consents;
using SaludConecta.Consent.Domain.Integrity;
using SaludConecta.Consent.Domain.Professionals;
using static SaludConecta.Consent.UnitTests.Domain.ConsentTestData;

namespace SaludConecta.Consent.UnitTests.Application;

public sealed class CreateAccessRequestCommandHandlerTests
{
    private readonly Mock<IAccessRequestRepository> _requests = new();
    private readonly Mock<IConsentEventStore> _eventStore = new();
    private readonly Mock<IConsentReadModel> _consents = new();
    private readonly Mock<IProfessionalDeactivationRepository> _deactivations = new();
    private readonly TransactionSpy _transaction = new();

    public CreateAccessRequestCommandHandlerTests()
    {
        _consents
            .Setup(c => c.ListActiveAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
    }

    [Fact]
    public async Task Should_CreatePendingRequestWithEvidenceAndEvent_When_InputIsValid()
    {
        var handler = CreateHandler();

        var view = await handler.HandleAsync(ValidCommand(), CancellationToken.None);

        Assert.Equal(AccessRequestStatus.PENDING, view.Status);
        _requests.Verify(r => r.Add(It.IsAny<AccessRequest>()), Times.Once);
        _eventStore.Verify(s => s.Append(It.Is<ConsentEvent>(e => e.Type == ConsentEventType.REQUESTED)), Times.Once);
        var evidence = Assert.Single(_transaction.Evidence);
        Assert.Equal(EvidenceSubjectType.CONSENT_EVENT, evidence.SubjectType);
        Assert.Equal(PatientId.ToString(), evidence.ChainKey);
        Assert.IsType<AccessRequestedEvent>(Assert.Single(_transaction.Events));
        _transaction.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Should_RejectAndPersistNothing_When_JustificationIsMissing()
    {
        var handler = CreateHandler();

        var exception = await Assert.ThrowsAsync<RequestValidationException>(() =>
            handler.HandleAsync(ValidCommand() with { Justification = null }, CancellationToken.None));

        Assert.Equal("La justificación clínica es obligatoria.", Assert.Single(exception.Errors["justification"]));
        _requests.Verify(r => r.Add(It.IsAny<AccessRequest>()), Times.Never);
        _transaction.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Should_ReportEveryInvalidField_When_SeveralAreWrong()
    {
        var handler = CreateHandler();

        var exception = await Assert.ThrowsAsync<RequestValidationException>(() => handler.HandleAsync(
            new CreateAccessRequestCommand(ProfessionalId, EstablishmentId, null, "OTHER", ["XRAYS"], 0, "breve"),
            CancellationToken.None));

        Assert.Equal(new[] { "justification", "patientId", "purpose", "scope", "validityHours" }, exception.Errors.Keys.Order());
    }

    [Fact]
    public async Task Should_Conflict_When_PendingRequestAlreadyExists()
    {
        _requests.Setup(r => r.ExistsPendingAsync(ProfessionalId, PatientId, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var handler = CreateHandler();

        await Assert.ThrowsAsync<ConflictException>(() => handler.HandleAsync(ValidCommand(), CancellationToken.None));
    }

    [Fact]
    public async Task Should_RejectAsInvalid_When_PatientIsUnknown()
    {
        var handler = CreateHandler(HandlerFixtures.Directory(patientExists: false));

        var exception = await Assert.ThrowsAsync<RequestValidationException>(() => handler.HandleAsync(ValidCommand(), CancellationToken.None));

        Assert.True(exception.Errors.ContainsKey("patientId"));
    }

    [Fact]
    public async Task Should_Forbid_When_ProfessionalIsDeactivated()
    {
        _deactivations.Setup(d => d.IsDeactivatedAsync(ProfessionalId, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await Assert.ThrowsAsync<ForbiddenException>(() => CreateHandler().HandleAsync(ValidCommand(), CancellationToken.None));
        _requests.Verify(r => r.Add(It.IsAny<AccessRequest>()), Times.Never);
    }

    private static CreateAccessRequestCommand ValidCommand() => new(
        ProfessionalId,
        EstablishmentId,
        PatientId,
        "CONSULTATION",
        ["ALLERGIES", "CONDITIONS", "MEDICATIONS", "OBSERVATIONS"],
        72,
        "Control de hipertensión, revisar medicación actual.");

    private CreateAccessRequestCommandHandler CreateHandler(Mock<SaludConecta.Consent.Application.Abstractions.IIdentityDirectory>? directory = null)
    {
        directory ??= HandlerFixtures.Directory();
        return new CreateAccessRequestCommandHandler(
            _requests.Object,
            _eventStore.Object,
            _consents.Object,
            directory.Object,
            _deactivations.Object,
            _transaction,
            _transaction,
            _transaction.UnitOfWork.Object,
            HandlerFixtures.People(directory),
            HandlerFixtures.Clock());
    }
}
