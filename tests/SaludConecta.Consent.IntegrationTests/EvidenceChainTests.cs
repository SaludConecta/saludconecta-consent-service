using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Integrity;
using SaludConecta.Consent.Domain.Integrity;
using SaludConecta.Consent.Infrastructure.Persistence;
using SaludConecta.Consent.IntegrationTests.Infrastructure;

namespace SaludConecta.Consent.IntegrationTests;

[Collection(ConsentApiCollection.Name)]
public sealed class EvidenceChainTests(ConsentApiFactory factory)
{
    [Fact]
    public async Task Should_ChainAndSignEntries_When_RecordedForSamePatient()
    {
        var chainKey = Guid.NewGuid().ToString();
        var firstSubject = Guid.NewGuid();
        var secondSubject = Guid.NewGuid();

        await RecordAsync(new EvidenceSubject(EvidenceSubjectType.CONSENT_EVENT, firstSubject, chainKey, Content("first")));
        await RecordAsync(new EvidenceSubject(EvidenceSubjectType.ACCESS_RECORD, secondSubject, chainKey, Content("second")));

        var entries = await LoadChainAsync(chainKey);
        var signer = factory.Services.GetRequiredService<IEvidenceSigner>();
        Assert.Equal([1L, 2L], entries.Select(entry => entry.Sequence));
        Assert.Equal(EvidenceEntry.GenesisHash, entries[0].PreviousHash);
        Assert.Equal(entries[0].ContentHash, entries[1].PreviousHash);
        Assert.Equal(EvidenceHashing.ContentHash(Content("second")), entries[1].ContentHash);
        Assert.All(entries, entry => Assert.True(signer.Verify(EvidenceHashing.SignedBytes(entry.Link), entry.Signature, entry.SigningKeyId)));
    }

    [Fact]
    public async Task Should_KeepConsecutiveSequences_When_WritersRunConcurrently()
    {
        var chainKey = Guid.NewGuid().ToString();

        await Task.WhenAll(Enumerable.Range(0, 10).Select(index =>
            RecordAsync(new EvidenceSubject(EvidenceSubjectType.ACCESS_RECORD, Guid.NewGuid(), chainKey, Content($"access-{index}")))));

        var entries = await LoadChainAsync(chainKey);
        Assert.Equal(Enumerable.Range(1, 10).Select(i => (long)i), entries.Select(entry => entry.Sequence));
        for (var i = 1; i < entries.Count; i++)
        {
            Assert.Equal(entries[i - 1].ContentHash, entries[i].PreviousHash);
        }
    }

    [Fact]
    public async Task Should_RejectUpdateAndDelete_When_ModifyingEvidenceEntries()
    {
        var chainKey = Guid.NewGuid().ToString();
        await RecordAsync(new EvidenceSubject(EvidenceSubjectType.CONSENT_EVENT, Guid.NewGuid(), chainKey, Content("x")));
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);

        var update = new NpgsqlCommand($"UPDATE evidence_entries SET content_hash = repeat('f', 64) WHERE chain_key = '{chainKey}'", connection);
        var delete = new NpgsqlCommand($"DELETE FROM evidence_entries WHERE chain_key = '{chainKey}'", connection);

        var updateError = await Assert.ThrowsAsync<PostgresException>(() => update.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
        var deleteError = await Assert.ThrowsAsync<PostgresException>(() => delete.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
        Assert.Contains("insert-only", updateError.MessageText, StringComparison.Ordinal);
        Assert.Contains("insert-only", deleteError.MessageText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Should_AllowSettingAnchorOnlyOnce_When_EntryIsAnchored()
    {
        var chainKey = Guid.NewGuid().ToString();
        await RecordAsync(new EvidenceSubject(EvidenceSubjectType.CONSENT_EVENT, Guid.NewGuid(), chainKey, Content("x")));
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);

        var setAnchor = new NpgsqlCommand($"UPDATE evidence_entries SET anchor_id = gen_random_uuid() WHERE chain_key = '{chainKey}'", connection);

        Assert.Equal(1, await setAnchor.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
        var error = await Assert.ThrowsAsync<PostgresException>(() => setAnchor.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
        Assert.Contains("insert-only", error.MessageText, StringComparison.Ordinal);
    }

    private static JsonObject Content(string value) => new() { ["value"] = value };

    private async Task RecordAsync(EvidenceSubject subject)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IEvidenceRecorder>().Record(subject);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(CancellationToken.None);
    }

    private async Task<List<EvidenceEntry>> LoadChainAsync(string chainKey)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ConsentDbContext>().EvidenceEntries
            .Where(entry => entry.ChainKey == chainKey)
            .OrderBy(entry => entry.Sequence)
            .ToListAsync();
    }
}
