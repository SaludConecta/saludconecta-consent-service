using SaludConecta.Consent.Domain.Common;
using SaludConecta.Consent.Domain.Integrity;

namespace SaludConecta.Consent.UnitTests.Domain;

public sealed class EvidenceEntryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Should_StartAtSequenceOneWithGenesisHash_When_ChainIsEmpty()
    {
        var link = EvidenceEntry.NextLink(null, "patient-1", EvidenceSubjectType.CONSENT_EVENT, Guid.NewGuid(), new string('a', 64));

        Assert.Equal(1, link.Sequence);
        Assert.Equal(EvidenceEntry.GenesisHash, link.PreviousHash);
    }

    [Fact]
    public void Should_LinkToPreviousContentHash_When_ChainHasEntries()
    {
        var first = EvidenceEntry.Create(
            EvidenceEntry.NextLink(null, "patient-1", EvidenceSubjectType.CONSENT_EVENT, Guid.NewGuid(), new string('a', 64)),
            "signature",
            "key",
            Now);

        var second = EvidenceEntry.NextLink(first, "patient-1", EvidenceSubjectType.ACCESS_RECORD, Guid.NewGuid(), new string('b', 64));

        Assert.Equal(2, second.Sequence);
        Assert.Equal(first.ContentHash, second.PreviousHash);
    }

    [Fact]
    public void Should_Reject_When_PreviousEntryBelongsToAnotherChain()
    {
        var other = EvidenceEntry.Create(
            EvidenceEntry.NextLink(null, "patient-2", EvidenceSubjectType.CONSENT_EVENT, Guid.NewGuid(), new string('a', 64)),
            "signature",
            "key",
            Now);

        Assert.Throws<ArgumentException>(() =>
            EvidenceEntry.NextLink(other, "patient-1", EvidenceSubjectType.CONSENT_EVENT, Guid.NewGuid(), new string('b', 64)));
    }

    [Fact]
    public void Should_RejectSecondAnchor_When_EntryIsAlreadyAnchored()
    {
        var entry = EvidenceEntry.Create(
            EvidenceEntry.NextLink(null, "patient-1", EvidenceSubjectType.CONSENT_EVENT, Guid.NewGuid(), new string('a', 64)),
            "signature",
            "key",
            Now);
        entry.MarkAnchored(Guid.NewGuid());

        Assert.Throws<BusinessRuleViolationException>(() => entry.MarkAnchored(Guid.NewGuid()));
    }
}
