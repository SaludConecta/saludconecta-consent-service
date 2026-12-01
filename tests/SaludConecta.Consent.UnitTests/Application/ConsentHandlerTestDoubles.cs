using Microsoft.Extensions.Time.Testing;
using Moq;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.IntegrationEvents;
using SaludConecta.Consent.Application.Integrity;
using SaludConecta.Consent.Application.People;
using SaludConecta.Consent.UnitTests.Domain;

namespace SaludConecta.Consent.UnitTests.Application;

/// <summary>Captures what a handler records in its transaction (evidence and outbox).</summary>
internal sealed class TransactionSpy : IEvidenceRecorder, IIntegrationEventOutbox
{
    public List<EvidenceSubject> Evidence { get; } = [];

    public List<IIntegrationEvent> Events { get; } = [];

    public Mock<IUnitOfWork> UnitOfWork { get; } = new();

    public void Record(EvidenceSubject subject) => Evidence.Add(subject);

    public void Enqueue(IIntegrationEvent integrationEvent) => Events.Add(integrationEvent);
}

internal static class HandlerFixtures
{
    public static FakeTimeProvider Clock() => new(ConsentTestData.Now);

    public static Mock<IIdentityDirectory> Directory(bool patientExists = true)
    {
        var directory = new Mock<IIdentityDirectory>();
        directory
            .Setup(d => d.FindUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => patientExists
                ? new DirectoryUser(id, "PATIENT", "Rosa Huamán", null, id, "ACTIVE", true)
                : null);
        return directory;
    }

    public static PeopleResolver People(Mock<IIdentityDirectory> directory) => new(directory.Object);
}
