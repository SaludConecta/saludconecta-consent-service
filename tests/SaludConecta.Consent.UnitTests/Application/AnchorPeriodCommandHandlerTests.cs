using Moq;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Application.Integrity;
using SaludConecta.Consent.Domain.Integrity;
using static SaludConecta.Consent.UnitTests.Domain.ConsentTestData;

namespace SaludConecta.Consent.UnitTests.Application;

public sealed class AnchorPeriodCommandHandlerTests
{
    private static readonly DateOnly Yesterday = DateOnly.FromDateTime(Now.UtcDateTime).AddDays(-1);
    private readonly Mock<IEvidenceEntryRepository> _evidence = new();
    private readonly Mock<IAnchorRepository> _anchors = new();
    private readonly Mock<IAnchoringLedger> _ledger = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private Anchor? _added;

    public AnchorPeriodCommandHandlerTests() =>
        _anchors.Setup(a => a.Add(It.IsAny<Anchor>())).Callback<Anchor>(anchor => _added = anchor);

    [Fact]
    public void Should_CountDaysSinceUnixEpoch_When_ComputingPeriodId()
    {
        Assert.Equal(0, Anchor.PeriodIdOf(new DateOnly(1970, 1, 1)));
        Assert.Equal(20788, Anchor.PeriodIdOf(new DateOnly(2026, 12, 1)));
        Assert.Equal(new DateOnly(2026, 12, 1), Anchor.PeriodOf(20788));
    }

    [Fact] // @TS017 Anclaje diario
    public async Task Should_PublishOnlyTheSaltedRootOfTheDay_When_EntriesExist()
    {
        var entries = Entries(3);
        _evidence.Setup(e => e.ListUnanchoredAsync(Anchor.BoundsOf(Yesterday).Start, Anchor.BoundsOf(Yesterday).End, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entries);
        byte[]? published = null;
        _ledger.Setup(l => l.PublishAsync(Anchor.PeriodIdOf(Yesterday), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .Callback<long, byte[], CancellationToken>((_, root, _) => published = root)
            .ReturnsAsync("0xabc");

        var view = await CreateHandler().HandleAsync(new AnchorPeriodCommand(Yesterday), CancellationToken.None);

        Assert.Equal(AnchorStatus.ANCHORED, view!.Status);
        Assert.Equal(3, view.LeafCount);
        Assert.Equal("0xabc", view.TransactionHash);
        Assert.All(entries, entry => Assert.Equal(_added!.Id, entry.AnchorId));
        Assert.Equal(_added!.Root, EvidenceHashing.Hex(published));
        var merkleRoot = MerkleTree.ComputeRoot(MerkleTree.Order(entries).Select(MerkleTree.Leaf).ToList());
        Assert.Equal(EvidenceHashing.Hex(MerkleTree.SaltedRoot(merkleRoot, Convert.FromHexString(_added.Salt))), _added.Root);
        Assert.DoesNotContain(entries, entry => entry.ContentHash == EvidenceHashing.Hex(published));
        _ledger.Verify(l => l.PublishAsync(It.IsAny<long>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Should_DoNothing_When_DayHasNoEntries()
    {
        _evidence.Setup(e => e.ListUnanchoredAsync(It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);

        Assert.Null(await CreateHandler().HandleAsync(new AnchorPeriodCommand(Yesterday), CancellationToken.None));
        _ledger.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Should_KeepAnchorAsFailed_When_NetworkIsUnavailable()
    {
        _evidence.Setup(e => e.ListUnanchoredAsync(It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync(Entries(2));
        _ledger.Setup(l => l.FindAsync(It.IsAny<long>(), It.IsAny<CancellationToken>())).ThrowsAsync(new DependencyUnavailableException("sin red"));

        await Assert.ThrowsAsync<DependencyUnavailableException>(() => CreateHandler().HandleAsync(new AnchorPeriodCommand(Yesterday), CancellationToken.None));

        Assert.Equal(AnchorStatus.FAILED, _added!.Status);
    }

    [Fact]
    public async Task Should_ReuseTheSameRoot_When_RetryingFailedAnchor()
    {
        var failed = Anchor.Create(Yesterday, 2, new string('a', 64), new string('b', 64), new string('c', 64), Now);
        failed.MarkFailed();
        _anchors.Setup(a => a.FindByPeriodAsync(failed.PeriodId, It.IsAny<CancellationToken>())).ReturnsAsync(failed);
        _ledger.Setup(l => l.PublishAsync(failed.PeriodId, It.IsAny<byte[]>(), It.IsAny<CancellationToken>())).ReturnsAsync("0xdef");

        await CreateHandler().HandleAsync(new AnchorPeriodCommand(Yesterday), CancellationToken.None);

        _ledger.Verify(l => l.PublishAsync(failed.PeriodId, It.Is<byte[]>(root => EvidenceHashing.Hex(root) == failed.Root), It.IsAny<CancellationToken>()));
        _evidence.Verify(e => e.ListUnanchoredAsync(It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Equal(AnchorStatus.ANCHORED, failed.Status);
    }

    [Fact]
    public async Task Should_MarkAnchoredWithoutResending_When_RootIsAlreadyOnChain()
    {
        var pending = Anchor.Create(Yesterday, 2, new string('a', 64), new string('b', 64), new string('c', 64), Now);
        _anchors.Setup(a => a.FindByPeriodAsync(pending.PeriodId, It.IsAny<CancellationToken>())).ReturnsAsync(pending);
        _ledger.Setup(l => l.FindAsync(pending.PeriodId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LedgerAnchor(Convert.FromHexString(pending.Root), Now));

        await CreateHandler().HandleAsync(new AnchorPeriodCommand(Yesterday), CancellationToken.None);

        Assert.Equal(AnchorStatus.ANCHORED, pending.Status);
        _ledger.Verify(l => l.PublishAsync(It.IsAny<long>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static List<EvidenceEntry> Entries(int count)
    {
        var entries = new List<EvidenceEntry>();
        EvidenceEntry? previous = null;
        for (var i = 0; i < count; i++)
        {
            var link = EvidenceEntry.NextLink(previous, PatientId.ToString(), EvidenceSubjectType.ACCESS_RECORD, Guid.NewGuid(), new string((char)('a' + i), 64));
            previous = EvidenceEntry.Create(link, "firma", "clave", Now.AddDays(-1));
            entries.Add(previous);
        }

        return entries;
    }

    private AnchorPeriodCommandHandler CreateHandler() =>
        new(_evidence.Object, _anchors.Object, _ledger.Object, _unitOfWork.Object, HandlerFixtures.Clock());
}
