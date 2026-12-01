using Moq;
using SaludConecta.Consent.Application.Consents;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Application.IntegrationEvents;
using SaludConecta.Consent.Domain.Common;
using SaludConecta.Consent.Domain.Consents;
using static SaludConecta.Consent.UnitTests.Domain.ConsentTestData;
using ConsentAggregate = SaludConecta.Consent.Domain.Consents.Consent;

namespace SaludConecta.Consent.UnitTests.Application;

public sealed class RevokeConsentCommandHandlerTests
{
    private readonly Mock<IConsentRepository> _consents = new();
    private readonly TransactionSpy _transaction = new();

    [Fact]
    public async Task Should_RevokeAndRecordEvidenceAndEvent_When_OwnerRevokes()
    {
        var consent = GrantedConsent();
        var handler = CreateHandler(consent);

        var view = await handler.HandleAsync(new RevokeConsentCommand(consent.Id, PatientId), CancellationToken.None);

        Assert.Equal(ConsentStatus.REVOKED, view.Status);
        _consents.Verify(c => c.SaveAsync(consent, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Single(_transaction.Evidence);
        Assert.IsType<ConsentRevokedEvent>(Assert.Single(_transaction.Events));
        _transaction.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Should_Forbid_When_AnotherPatientRevokes()
    {
        var consent = GrantedConsent();
        var handler = CreateHandler(consent);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            handler.HandleAsync(new RevokeConsentCommand(consent.Id, Guid.NewGuid()), CancellationToken.None));
        Assert.Empty(_transaction.Events);
    }

    [Fact]
    public async Task Should_ConflictWithoutNewEvent_When_AlreadyRevoked()
    {
        var consent = GrantedConsent();
        consent.Revoke(Now);
        consent.ClearPendingEvents();
        var handler = CreateHandler(consent);

        await Assert.ThrowsAsync<BusinessRuleViolationException>(() =>
            handler.HandleAsync(new RevokeConsentCommand(consent.Id, PatientId), CancellationToken.None));
        Assert.Empty(_transaction.Events);
        Assert.Empty(_transaction.Evidence);
        _transaction.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Should_ReportNotFound_When_ConsentDoesNotExist()
    {
        var handler = CreateHandler(null);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            handler.HandleAsync(new RevokeConsentCommand(Guid.NewGuid(), PatientId), CancellationToken.None));
    }

    private static ConsentAggregate GrantedConsent()
    {
        var consent = PendingRequest().Grant(null, null, Now.AddHours(-1));
        consent.ClearPendingEvents();
        return consent;
    }

    private RevokeConsentCommandHandler CreateHandler(ConsentAggregate? consent)
    {
        _consents.Setup(c => c.GetAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(consent);
        return new RevokeConsentCommandHandler(
            _consents.Object,
            _transaction,
            _transaction,
            _transaction.UnitOfWork.Object,
            HandlerFixtures.People(HandlerFixtures.Directory()),
            HandlerFixtures.Clock());
    }
}
