using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SaludConecta.Consent.Domain.Integrity;
using SaludConecta.Consent.Infrastructure.Persistence;
using SaludConecta.Consent.IntegrationTests.Infrastructure;
using static SaludConecta.Consent.IntegrationTests.Infrastructure.ConsentApi;

namespace SaludConecta.Consent.IntegrationTests;

/// <summary>Scenarios @TS003, @TS016, the denial parts of @US008/@US010 and @US035, and US015 status.</summary>
[Collection(ConsentApiCollection.Name)]
public sealed class AuthorizationAndAuditTests(ConsentApiFactory factory)
{
    [Fact] // @TS003 Autorización limitada al alcance
    public async Task Should_DenyOutOfScope_When_CategoryIsNotInConsent()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        var consentId = await factory.CreateActiveConsentAsync(luis, rosa, ["ALLERGIES", "MEDICATIONS"]);

        var observations = await CheckAsync(luis.AccountId, rosa.PatientId, "OBSERVATIONS");
        var allergies = await CheckAsync(luis.AccountId, rosa.PatientId, "ALLERGIES");

        Assert.Equal("DENIED", observations.GetProperty("decision").GetString());
        Assert.Equal("OUT_OF_SCOPE", observations.GetProperty("denialReason").GetString());
        Assert.Equal("GRANTED", allergies.GetProperty("decision").GetString());
        Assert.Equal("CONSENT", allergies.GetProperty("legalBasis").GetString());
        Assert.Equal(consentId, allergies.GetProperty("consentId").GetGuid());
        Assert.Equal(["ALLERGIES", "MEDICATIONS"], allergies.GetProperty("allowedCategories").EnumerateArray().Select(c => c.GetString()));
    }

    [Fact] // @TS003 Consentimiento vencido
    public async Task Should_DenyExpired_When_ConsentValidityEnded()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        await factory.CreateConsentInThePastAsync(luis, rosa, DateTimeOffset.UtcNow.AddDays(-2), hours: 24);

        var result = await CheckAsync(luis.AccountId, rosa.PatientId, "ALLERGIES");

        Assert.Equal("DENIED", result.GetProperty("decision").GetString());
        Assert.Equal("EXPIRED", result.GetProperty("denialReason").GetString());
    }

    [Fact] // @TS003 Profesional desactivado
    public async Task Should_DenyAccountInactive_When_ProfessionalDeactivatedEventArrives()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        await factory.CreateActiveConsentAsync(luis, rosa);
        Assert.Equal("GRANTED", (await CheckAsync(luis.AccountId, rosa.PatientId, "ALLERGIES")).GetProperty("decision").GetString());
        var payload = new { accountId = luis.AccountId, establishmentId = luis.EstablishmentId, deactivatedAt = DateTimeOffset.UtcNow };

        var eventId = await factory.PublishAsync("ProfessionalDeactivatedEvent", "professional-deactivated", payload);
        await factory.PublishAsync("ProfessionalDeactivatedEvent", "professional-deactivated", payload, eventId); // duplicate delivery

        await EventPublisher.EventuallyAsync(async () =>
            (await CheckAsync(luis.AccountId, rosa.PatientId, "ALLERGIES")).GetProperty("denialReason").GetString() == "ACCOUNT_INACTIVE");
        await EventPublisher.EventuallyAsync(async () => await CountInboxAsync(eventId) == 1);
        var status = await factory.ClientFor(luis).GetFromJsonAsync<JsonElement>($"/api/v1/patients/{rosa.PatientId}/authorization-status", Cancellation);
        Assert.Equal("NONE", status.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientFor(luis).RequestAccessAsync(factory.NewPatient().PatientId)).StatusCode);
    }

    [Fact] // @US010 los accesos posteriores de Luis se deniegan
    public async Task Should_Deny_When_ConsentWasRevoked()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        var consentId = await factory.CreateActiveConsentAsync(luis, rosa);
        await factory.ClientFor(rosa).PostAsync($"/api/v1/consents/{consentId}/revoke", null, Cancellation);

        var result = await CheckAsync(luis.AccountId, rosa.PatientId, "ALLERGIES");

        Assert.Equal("DENIED", result.GetProperty("decision").GetString());
        Assert.Equal("NO_CONSENT", result.GetProperty("denialReason").GetString());
    }

    [Fact] // @US008 Luis no puede consultar la información clínica de Rosa
    public async Task Should_Deny_When_RequestWasDenied()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        var requestId = await factory.CreatePendingRequestAsync(luis, rosa);
        await factory.ClientFor(rosa).PostAsync($"/api/v1/access-requests/{requestId}/deny", null, Cancellation);

        var result = await CheckAsync(luis.AccountId, rosa.PatientId, "ALLERGIES");

        Assert.Equal("NO_CONSENT", result.GetProperty("denialReason").GetString());
    }

    [Fact] // @US035 El acceso de emergencia no incluye documentos
    public async Task Should_GrantFixedScopeOnly_When_EmergencyAccessIsActive()
    {
        var luis = factory.NewProfessional();
        var jorge = factory.NewPatientWithoutAccount();
        var emergencyId = await factory.CreateEmergencyAccessAsync(luis, jorge);

        var documents = await CheckAsync(luis.AccountId, jorge.PatientId, "DOCUMENTS");
        var medications = await CheckAsync(luis.AccountId, jorge.PatientId, "MEDICATIONS");

        Assert.Equal("OUT_OF_SCOPE", documents.GetProperty("denialReason").GetString());
        Assert.Equal("EMERGENCY", medications.GetProperty("legalBasis").GetString());
        Assert.Equal(emergencyId, medications.GetProperty("emergencyAccessId").GetGuid());
    }

    [Fact]
    public async Task Should_GrantOwner_When_PatientReadsOwnInformation()
    {
        var rosa = factory.NewPatient();

        var result = await CheckAsync(rosa.AccountId, rosa.PatientId, "DOCUMENTS", "PATIENT");

        Assert.Equal("OWNER", result.GetProperty("legalBasis").GetString());
    }

    [Fact]
    public async Task Should_RequireServiceToken_When_CallingInternalEndpoints()
    {
        var rosa = factory.NewPatient();
        var body = new { actorId = rosa.AccountId, role = "PATIENT", patientId = rosa.PatientId, category = "ALLERGIES" };

        var anonymous = await factory.CreateClient().PostAsJsonAsync("/internal/v1/authorizations/check", body, Cancellation);
        var asPatient = await factory.ClientFor(rosa).PostAsJsonAsync("/internal/v1/authorizations/check", body, Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, asPatient.StatusCode);
    }

    [Fact] // @TS016 Todo acceso clínico queda registrado
    public async Task Should_RecordAccessWithEvidenceAndEvent_When_ProfessionalOpensSummary()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        var consentId = await factory.CreateActiveConsentAsync(luis, rosa);
        await using var events = await EventCapture.StartAsync(factory);

        var response = await RecordAsync(luis.AccountId, rosa.PatientId, "CONSENT", consentId: consentId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var recordId = (await response.ReadJsonAsync()).GetProperty("recordId").GetGuid();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ConsentDbContext>();
        var record = await db.AccessRecords.SingleAsync(r => r.Id == recordId, Cancellation);
        Assert.Equal(luis.AccountId, record.ActorId);
        Assert.Equal(luis.EstablishmentId, record.EstablishmentId);
        Assert.Equal(consentId, record.ConsentId);
        Assert.Equal("ALLERGIES", record.Category.ToString());
        Assert.True(await db.EvidenceEntries.AnyAsync(e => e.SubjectType == EvidenceSubjectType.ACCESS_RECORD && e.SubjectId == recordId, Cancellation));
        var envelope = await events.WaitForAsync("AccessRecordedEvent", payload => payload.GetProperty("recordId").GetGuid() == recordId);
        Assert.Equal("CONSENT", envelope.GetProperty("payload").GetProperty("legalBasis").GetString());
    }

    [Fact]
    public async Task Should_RejectRecord_When_ConsentBelongsToAnotherProfessional()
    {
        var luis = factory.NewProfessional();
        var ana = factory.NewProfessional("Ana Salas", TestPeople.HospitalRegional);
        var rosa = factory.NewPatient();
        var anasConsent = await factory.CreateActiveConsentAsync(ana, rosa);

        var response = await RecordAsync(luis.AccountId, rosa.PatientId, "CONSENT", consentId: anasConsent);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Should_KeepAccessRecordsInsertOnly_When_SomeoneTriesToUpdate()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        var consentId = await factory.CreateActiveConsentAsync(luis, rosa);
        var recordId = (await (await RecordAsync(luis.AccountId, rosa.PatientId, "CONSENT", consentId: consentId)).ReadJsonAsync()).GetProperty("recordId").GetGuid();
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancellation);

        var update = new NpgsqlCommand($"UPDATE access_records SET category = 'DOCUMENTS' WHERE record_id = '{recordId}'", connection);

        var exception = await Assert.ThrowsAsync<PostgresException>(() => update.ExecuteNonQueryAsync(Cancellation));
        Assert.Contains("insert-only", exception.MessageText, StringComparison.Ordinal);
    }

    [Fact] // US015 cabecera del paciente
    public async Task Should_ReportPendingThenAuthorized_When_RequestIsGranted()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        var client = factory.ClientFor(luis);
        var url = $"/api/v1/patients/{rosa.PatientId}/authorization-status";

        var none = await client.GetFromJsonAsync<JsonElement>(url, Cancellation);
        var requestId = await factory.CreatePendingRequestAsync(luis, rosa);
        var pending = await client.GetFromJsonAsync<JsonElement>(url, Cancellation);
        await factory.ClientFor(rosa).PostAsJsonAsync($"/api/v1/access-requests/{requestId}/grant", new { }, Cancellation);
        var authorized = await client.GetFromJsonAsync<JsonElement>(url, Cancellation);

        Assert.Equal("NONE", none.GetProperty("status").GetString());
        Assert.Equal("PENDING", pending.GetProperty("status").GetString());
        Assert.Equal("AUTHORIZED", authorized.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, authorized.GetProperty("validUntil").ValueKind);
    }

    [Fact]
    public async Task Should_ReportEmergencyActive_When_OnlyEmergencyAccessExists()
    {
        var luis = factory.NewProfessional();
        var jorge = factory.NewPatientWithoutAccount();
        await factory.CreateEmergencyAccessAsync(luis, jorge);

        var status = await factory.ClientFor(luis).GetFromJsonAsync<JsonElement>($"/api/v1/patients/{jorge.PatientId}/authorization-status", Cancellation);

        Assert.Equal("EMERGENCY_ACTIVE", status.GetProperty("status").GetString());
    }

    private async Task<JsonElement> CheckAsync(Guid actorId, Guid patientId, string category, string role = "PROFESSIONAL")
    {
        var response = await factory.ServiceClient().PostAsJsonAsync(
            "/internal/v1/authorizations/check",
            new { actorId, role, patientId, category },
            Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    private Task<HttpResponseMessage> RecordAsync(Guid actorId, Guid patientId, string legalBasis, Guid? consentId = null, Guid? emergencyAccessId = null) =>
        factory.ServiceClient().PostAsJsonAsync(
            "/internal/v1/access-records",
            new
            {
                actorId,
                role = legalBasis == "OWNER" ? "PATIENT" : "PROFESSIONAL",
                patientId,
                category = "ALLERGIES",
                resourceDescription = "Resumen clínico",
                resourceIds = new[] { "AllergyIntolerance/a-1" },
                legalBasis,
                consentId,
                emergencyAccessId,
            },
            Cancellation);

    private async Task<int> CountInboxAsync(Guid eventId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ConsentDbContext>().InboxMessages.CountAsync(m => m.EventId == eventId, Cancellation);
    }
}

/// <summary>@TS016 Fallo de auditoría bloquea la consulta: without a confirmed record the caller gets an error.</summary>
public sealed class AuditUnavailableTests(UnavailableDatabaseFactory factory) : IClassFixture<UnavailableDatabaseFactory>
{
    [Fact]
    public async Task Should_Return503_When_AccessCannotBeRecorded()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", TestJwt.Service());

        var response = await client.PostAsJsonAsync(
            "/internal/v1/access-records",
            new
            {
                actorId = Guid.NewGuid(),
                role = "PROFESSIONAL",
                patientId = Guid.NewGuid(),
                category = "ALLERGIES",
                resourceDescription = "Resumen clínico",
                legalBasis = "CONSENT",
                consentId = Guid.NewGuid(),
            },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.False((await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Contains("Resumen", StringComparison.Ordinal));
    }
}
