using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Integrity;
using SaludConecta.Consent.Domain.Integrity;
using SaludConecta.Consent.IntegrationTests.Infrastructure;
using static SaludConecta.Consent.IntegrationTests.Infrastructure.ConsentApi;

namespace SaludConecta.Consent.IntegrationTests;

/// <summary>Scenarios @US027, @US028, @US029 and @TS017.</summary>
[Collection(ConsentApiCollection.Name)]
public sealed class AccessHistoryAndVerificationTests(ConsentApiFactory factory)
{
    [Fact] // @US027 @US028 La paciente ve quién accedió a su información
    public async Task Should_ShowProfessionalEstablishmentDateAndConsentAtThatTime_When_PatientOpensAccess()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        var consentId = await factory.CreateActiveConsentAsync(luis, rosa, ["ALLERGIES", "MEDICATIONS"]);
        var recordId = await RecordAsync(luis.AccountId, rosa.PatientId, "CONSENT", consentId: consentId);
        var rosaClient = factory.ClientFor(rosa);
        await rosaClient.PostAsync($"/api/v1/consents/{consentId}/revoke", null, Cancellation); // later change must not alter the detail

        var list = await rosaClient.GetFromJsonAsync<JsonElement>("/api/v1/me/access-records", Cancellation);
        var detail = await rosaClient.GetFromJsonAsync<JsonElement>($"/api/v1/me/access-records/{recordId}", Cancellation);

        var item = Assert.Single(list.GetProperty("items").EnumerateArray());
        Assert.Equal(recordId, item.GetProperty("recordId").GetGuid());
        Assert.Equal(luis.FullName, item.GetProperty("actor").GetProperty("fullName").GetString());
        Assert.Equal(luis.EstablishmentId, item.GetProperty("establishment").GetProperty("establishmentId").GetGuid());
        Assert.Equal("Resumen clínico", item.GetProperty("resourceDescription").GetString());
        Assert.Equal("CONSENT", detail.GetProperty("legalBasis").GetString());
        var consentThen = detail.GetProperty("consentAtAccessTime");
        Assert.Equal(consentId, consentThen.GetProperty("consentId").GetGuid());
        Assert.Equal("ACTIVE", consentThen.GetProperty("status").GetString());
        Assert.Equal(["ALLERGIES", "MEDICATIONS"], consentThen.GetProperty("scope").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("emergencyAccess").ValueKind);
    }

    [Fact] // @US027 Acceso de emergencia visible para el paciente
    public async Task Should_MarkEmergencyAccessWithJustification_When_PatientReviewsAccesses()
    {
        var luis = factory.NewProfessional();
        var jorge = factory.NewPatient("Jorge Quispe");
        var emergencyId = await factory.CreateEmergencyAccessAsync(luis, jorge);
        var recordId = await RecordAsync(luis.AccountId, jorge.PatientId, "EMERGENCY", emergencyAccessId: emergencyId);
        var client = factory.ClientFor(jorge);

        var list = await client.GetFromJsonAsync<JsonElement>("/api/v1/me/access-records", Cancellation);
        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/v1/me/access-records/{recordId}", Cancellation);

        Assert.Equal("EMERGENCY", Assert.Single(list.GetProperty("items").EnumerateArray()).GetProperty("legalBasis").GetString());
        Assert.Equal(EmergencyApi.Justification, detail.GetProperty("emergencyAccess").GetProperty("justification").GetString());
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("consentAtAccessTime").ValueKind);
    }

    [Fact]
    public async Task Should_FilterByEstablishmentAndDates_When_Requested()
    {
        var luis = factory.NewProfessional();
        var ana = factory.NewProfessional("Ana Salas", TestPeople.HospitalRegional);
        var rosa = factory.NewPatient();
        await RecordAsync(luis.AccountId, rosa.PatientId, "CONSENT", consentId: await factory.CreateActiveConsentAsync(luis, rosa));
        await RecordAsync(ana.AccountId, rosa.PatientId, "CONSENT", consentId: await factory.CreateActiveConsentAsync(ana, rosa));
        var client = factory.ClientFor(rosa);
        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        var hospital = await client.GetFromJsonAsync<JsonElement>($"/api/v1/me/access-records?establishmentId={ana.EstablishmentId}", Cancellation);
        var todayOnly = await client.GetFromJsonAsync<JsonElement>($"/api/v1/me/access-records?from={today}&to={today}", Cancellation);
        var future = await client.GetFromJsonAsync<JsonElement>($"/api/v1/me/access-records?from={tomorrow}", Cancellation);
        var inverted = await client.GetAsync($"/api/v1/me/access-records?from={tomorrow}&to={today}", Cancellation);

        Assert.Equal(1, hospital.GetProperty("total").GetInt32());
        Assert.Equal(2, todayOnly.GetProperty("total").GetInt32());
        Assert.Equal(0, future.GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, inverted.StatusCode);
    }

    [Fact]
    public async Task Should_Forbid_When_PatientOpensAnotherPatientsAccess()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        var recordId = await RecordAsync(luis.AccountId, rosa.PatientId, "CONSENT", consentId: await factory.CreateActiveConsentAsync(luis, rosa));
        var other = factory.ClientFor(factory.NewPatient("Pedro Ramos"));

        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"/api/v1/me/access-records/{recordId}", Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsync($"/api/v1/me/access-records/{recordId}/verify", null, Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/v1/me/access-records/{Guid.NewGuid()}", Cancellation)).StatusCode);
    }

    [Fact] // @US029 @TS017 Verificación de un evento aún no anclado
    public async Task Should_ReturnMatchPendingAnchor_When_EventIsFromToday()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        var consentId = await factory.CreateActiveConsentAsync(luis, rosa);
        var eventId = await GrantedEventIdAsync(rosa, consentId);

        var result = await VerifyAsync(factory.ClientFor(rosa), $"/api/v1/me/consent-events/{eventId}/verify");

        Assert.Equal("MATCH_PENDING_ANCHOR", result.GetProperty("result").GetString());
        Assert.Matches("^[0-9a-f]{64}$", result.GetProperty("contentHash").GetString());
        Assert.Equal(JsonValueKind.Null, result.GetProperty("anchoredAt").ValueKind);
    }

    [Fact] // @US029 @TS017 Detección de alteración
    public async Task Should_ReturnMismatch_When_AccessRecordWasModifiedInDatabase()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        var recordId = await RecordAsync(luis.AccountId, rosa.PatientId, "CONSENT", consentId: await factory.CreateActiveConsentAsync(luis, rosa));
        var client = factory.ClientFor(rosa);
        Assert.Equal("MATCH_PENDING_ANCHOR", (await VerifyAsync(client, $"/api/v1/me/access-records/{recordId}/verify")).GetProperty("result").GetString());

        await TamperAsync($"UPDATE access_records SET category = 'DOCUMENTS' WHERE record_id = '{recordId}'");

        Assert.Equal("MISMATCH", (await VerifyAsync(client, $"/api/v1/me/access-records/{recordId}/verify")).GetProperty("result").GetString());
    }

    [Fact] // @TS017 Anclaje diario + @US029 Verificación de un evento anclado
    public async Task Should_AnchorOneSaltedRootPerDayAndVerifyAgainstIt_When_AnchoringRuns()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        var consentId = await factory.CreateActiveConsentAsync(luis, rosa);
        var recordId = await RecordAsync(luis.AccountId, rosa.PatientId, "CONSENT", consentId: consentId);
        var eventId = await GrantedEventIdAsync(rosa, consentId);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        AnchorView? anchor;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            anchor = await scope.ServiceProvider.GetRequiredService<ICommandHandler<AnchorPeriodCommand, AnchorView?>>()
                .HandleAsync(new AnchorPeriodCommand(today), Cancellation);
        }

        Assert.Equal(AnchorStatus.ANCHORED, anchor!.Status);
        var published = Assert.Single(factory.Ledger.Anchors, a => a.Key == Anchor.PeriodIdOf(today)).Value;
        Assert.Equal(32, published.Root.Length);
        var client = factory.ClientFor(rosa);
        var verifiedEvent = await VerifyAsync(client, $"/api/v1/me/consent-events/{eventId}/verify");
        var verifiedRecord = await VerifyAsync(client, $"/api/v1/me/access-records/{recordId}/verify");
        Assert.Equal("MATCH_ANCHORED", verifiedEvent.GetProperty("result").GetString());
        Assert.NotEqual(JsonValueKind.Null, verifiedEvent.GetProperty("anchoredAt").ValueKind);
        Assert.Equal(anchor.TransactionHash, verifiedEvent.GetProperty("transactionHash").GetString());
        Assert.NotEqual(Convert.ToHexStringLower(published.Root), verifiedEvent.GetProperty("contentHash").GetString());
        Assert.Equal("MATCH_ANCHORED", verifiedRecord.GetProperty("result").GetString());

        // A second run for the same day does not publish again.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ICommandHandler<AnchorPeriodCommand, AnchorView?>>()
                .HandleAsync(new AnchorPeriodCommand(today), Cancellation);
        }

        Assert.Same(published, factory.Ledger.Anchors[Anchor.PeriodIdOf(today)]);

        // Entries written after the anchor wait for it; a chain that cannot be read gives UNVERIFIABLE.
        var later = await RecordAsync(luis.AccountId, rosa.PatientId, "CONSENT", consentId: consentId);
        Assert.Equal("MATCH_PENDING_ANCHOR", (await VerifyAsync(client, $"/api/v1/me/access-records/{later}/verify")).GetProperty("result").GetString());
        factory.Ledger.Unavailable = true;
        try
        {
            Assert.Equal("UNVERIFIABLE", (await VerifyAsync(client, $"/api/v1/me/access-records/{recordId}/verify")).GetProperty("result").GetString());
        }
        finally
        {
            factory.Ledger.Unavailable = false;
        }

        // A different root on-chain means the evidence no longer matches.
        factory.Ledger.Overwrite(Anchor.PeriodIdOf(today), new byte[32]);
        try
        {
            Assert.Equal("MISMATCH", (await VerifyAsync(client, $"/api/v1/me/access-records/{recordId}/verify")).GetProperty("result").GetString());
        }
        finally
        {
            factory.Ledger.Overwrite(Anchor.PeriodIdOf(today), published.Root);
        }
    }

    [Fact]
    public async Task Should_HideDevAnchoring_When_NotInDevelopment()
    {
        var response = await factory.ClientFor(factory.NewAdmin(), "ADMIN").PostAsync("/dev/anchoring/run", null, Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<Guid> RecordAsync(Guid actorId, Guid patientId, string legalBasis, Guid? consentId = null, Guid? emergencyAccessId = null)
    {
        var response = await factory.ServiceClient().PostAsJsonAsync(
            "/internal/v1/access-records",
            new
            {
                actorId,
                role = "PROFESSIONAL",
                patientId,
                category = "ALLERGIES",
                resourceDescription = "Resumen clínico",
                resourceIds = new[] { "AllergyIntolerance/a-1" },
                legalBasis,
                consentId,
                emergencyAccessId,
            },
            Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadJsonAsync()).GetProperty("recordId").GetGuid();
    }

    private async Task<Guid> GrantedEventIdAsync(TestPatient patient, Guid consentId)
    {
        var history = await factory.ClientFor(patient).GetFromJsonAsync<JsonElement>($"/api/v1/me/consents/{consentId}/history", Cancellation);
        return history.EnumerateArray().Single(e => e.GetProperty("type").GetString() == "GRANTED").GetProperty("eventId").GetGuid();
    }

    private static async Task<JsonElement> VerifyAsync(HttpClient client, string url)
    {
        var response = await client.PostAsync(url, null, Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    /// <summary>Simulates a direct modification by someone with database superuser rights (triggers skipped).</summary>
    private async Task TamperAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancellation);
        await using var command = new NpgsqlCommand($"SET session_replication_role = replica; {sql}; SET session_replication_role = origin;", connection);
        await command.ExecuteNonQueryAsync(Cancellation);
    }
}
