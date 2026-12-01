using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SaludConecta.Consent.Domain.Integrity;
using SaludConecta.Consent.Infrastructure.Jobs;
using SaludConecta.Consent.Infrastructure.Persistence;
using SaludConecta.Consent.IntegrationTests.Infrastructure;
using static SaludConecta.Consent.IntegrationTests.Infrastructure.ConsentApi;

namespace SaludConecta.Consent.IntegrationTests;

/// <summary>Scenarios of features/consent-traceability.feature: US007–US011.</summary>
[Collection(ConsentApiCollection.Name)]
public sealed class ConsentLifecycleTests(ConsentApiFactory factory)
{
    [Fact] // @US007 Solicitud de acceso con justificación
    public async Task Should_CreatePendingRequestAndPublishEvent_When_ProfessionalRequestsWithJustification()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        await using var events = await EventCapture.StartAsync(factory);

        var response = await factory.ClientFor(luis).RequestAccessAsync(rosa.PatientId, validityHours: 72);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal("PENDING", body.GetProperty("status").GetString());
        Assert.Equal(72, body.GetProperty("validityHours").GetInt32());
        Assert.Equal(SummaryScope, body.GetProperty("scope").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal("Rosa Huamán", body.GetProperty("patient").GetProperty("fullName").GetString());
        Assert.Equal("Luis Mendoza", body.GetProperty("professional").GetProperty("fullName").GetString());
        Assert.Equal("C.S. Santa Rosa", body.GetProperty("professional").GetProperty("establishment").GetProperty("name").GetString());
        var requestId = body.GetProperty("requestId").GetGuid();

        var envelope = await events.WaitForAsync("AccessRequestedEvent", payload => payload.GetProperty("requestId").GetGuid() == requestId);
        Assert.Equal("consent-service", envelope.GetProperty("producer").GetString());
        var payload = envelope.GetProperty("payload");
        Assert.Equal(rosa.PatientId, payload.GetProperty("patientId").GetGuid());
        Assert.Equal(luis.EstablishmentId, payload.GetProperty("establishmentId").GetGuid());
        Assert.Equal("CONSULTATION", payload.GetProperty("purpose").GetString());
        Assert.False(payload.TryGetProperty("justification", out _));
    }

    [Fact] // @US007 Solicitud sin justificación
    public async Task Should_RejectWithJustificationError_When_JustificationIsMissing()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();

        var response = await factory.ClientFor(luis).RequestAccessAsync(rosa.PatientId, justification: null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.ReadJsonAsync();
        Assert.Equal("La justificación clínica es obligatoria.", problem.GetProperty("errors").GetProperty("justification")[0].GetString());
        var list = await factory.ClientFor(luis).GetFromJsonAsync<System.Text.Json.JsonElement>($"/api/v1/access-requests?patientId={rosa.PatientId}", Cancellation);
        Assert.Equal(0, list.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Should_Conflict_When_RequestIsAlreadyPending()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        await factory.CreatePendingRequestAsync(luis, rosa);

        var second = await factory.ClientFor(luis).RequestAccessAsync(rosa.PatientId);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Should_Forbid_When_PatientOrAdminCallsProfessionalEndpoint()
    {
        var rosa = factory.NewPatient();
        var admin = factory.NewAdmin();

        var asPatient = await factory.ClientFor(rosa).RequestAccessAsync(rosa.PatientId);
        var asAdmin = await factory.ClientFor(admin, "ADMIN").RequestAccessAsync(rosa.PatientId);
        var anonymous = await factory.CreateClient().RequestAccessAsync(rosa.PatientId);

        Assert.Equal(HttpStatusCode.Forbidden, asPatient.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, asAdmin.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task Should_Reject_When_TokenIsSignedWithUnknownKey()
    {
        var rosa = factory.NewPatient();
        using var otherKey = System.Security.Cryptography.RSA.Create(2048);
        var forged = TestJwt.CreateWithKey(
            new Microsoft.IdentityModel.Tokens.RsaSecurityKey(otherKey) { KeyId = "forged" },
            rosa.AccountId,
            "PATIENT",
            new System.Security.Claims.Claim("patientId", rosa.PatientId.ToString()));

        var response = await factory.CreateClientWithToken(forged).GetAsync("/api/v1/me/consents", Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact] // @US008 La paciente otorga el consentimiento
    public async Task Should_CreateActiveConsentWithEvidenceAndEvent_When_PatientGrants()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        var requestId = await factory.CreatePendingRequestAsync(luis, rosa, hours: 72);
        await using var events = await EventCapture.StartAsync(factory);
        var rosaClient = factory.ClientFor(rosa);

        var detail = await (await rosaClient.GetAsync($"/api/v1/access-requests/{requestId}", Cancellation)).ReadJsonAsync();
        var granted = await rosaClient.PostAsJsonAsync($"/api/v1/access-requests/{requestId}/grant", new { }, Cancellation);

        Assert.Equal("Luis Mendoza", detail.GetProperty("professional").GetProperty("fullName").GetString());
        Assert.Equal("Control de hipertensión, revisar medicación actual.", detail.GetProperty("justification").GetString());
        Assert.Equal(HttpStatusCode.Created, granted.StatusCode);
        var consent = await granted.ReadJsonAsync();
        var consentId = consent.GetProperty("consentId").GetGuid();
        Assert.Equal("ACTIVE", consent.GetProperty("status").GetString());
        Assert.Equal(SummaryScope, consent.GetProperty("scope").EnumerateArray().Select(c => c.GetString()));
        var validity = consent.GetProperty("validUntil").GetDateTimeOffset() - consent.GetProperty("validFrom").GetDateTimeOffset();
        Assert.Equal(TimeSpan.FromHours(72), validity);

        var history = await rosaClient.GetFromJsonAsync<System.Text.Json.JsonElement>($"/api/v1/me/consents/{consentId}/history", Cancellation);
        var grantedEventId = history.EnumerateArray().Single(e => e.GetProperty("type").GetString() == "GRANTED").GetProperty("eventId").GetGuid();
        Assert.True(await HasEvidenceAsync(EvidenceSubjectType.CONSENT_EVENT, grantedEventId, rosa.PatientId));

        var envelope = await events.WaitForAsync("ConsentGrantedEvent", payload => payload.GetProperty("consentId").GetGuid() == consentId);
        Assert.Equal(luis.AccountId, envelope.GetProperty("payload").GetProperty("professionalId").GetGuid());
        Assert.Equal(4, envelope.GetProperty("payload").GetProperty("scope").GetArrayLength());

        var request = await rosaClient.GetFromJsonAsync<System.Text.Json.JsonElement>($"/api/v1/access-requests/{requestId}", Cancellation);
        Assert.Equal("GRANTED", request.GetProperty("status").GetString());
        Assert.Equal(consentId, request.GetProperty("consentId").GetGuid());
    }

    [Fact]
    public async Task Should_GrantReducedScopeAndValidity_When_PatientReducesThem()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        var requestId = await factory.CreatePendingRequestAsync(luis, rosa, hours: 72);

        var granted = await factory.ClientFor(rosa).PostAsJsonAsync(
            $"/api/v1/access-requests/{requestId}/grant",
            new { scope = new[] { "ALLERGIES" }, validityHours = 24 },
            Cancellation);

        var consent = await granted.ReadJsonAsync();
        Assert.Equal(["ALLERGIES"], consent.GetProperty("scope").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal(TimeSpan.FromHours(24), consent.GetProperty("validUntil").GetDateTimeOffset() - consent.GetProperty("validFrom").GetDateTimeOffset());
    }

    [Fact]
    public async Task Should_Forbid_When_AnotherPatientTriesToDecide()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        var pedro = factory.NewPatient("Pedro Ramos");
        var requestId = await factory.CreatePendingRequestAsync(luis, rosa);

        var grant = await factory.ClientFor(pedro).PostAsJsonAsync($"/api/v1/access-requests/{requestId}/grant", new { }, Cancellation);
        var read = await factory.ClientFor(pedro).GetAsync($"/api/v1/access-requests/{requestId}", Cancellation);

        Assert.Equal(HttpStatusCode.Forbidden, grant.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, read.StatusCode);
    }

    [Fact] // @US008 La paciente deniega la solicitud
    public async Task Should_LeaveRequestDenied_When_PatientDenies()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        var requestId = await factory.CreatePendingRequestAsync(luis, rosa);
        await using var events = await EventCapture.StartAsync(factory);

        var denied = await factory.ClientFor(rosa).PostAsync($"/api/v1/access-requests/{requestId}/deny", null, Cancellation);
        var grantAfterDeny = await factory.ClientFor(rosa).PostAsJsonAsync($"/api/v1/access-requests/{requestId}/grant", new { }, Cancellation);

        Assert.Equal(HttpStatusCode.OK, denied.StatusCode);
        Assert.Equal("DENIED", (await denied.ReadJsonAsync()).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, grantAfterDeny.StatusCode);
        await events.WaitForAsync("ConsentDeniedEvent", payload => payload.GetProperty("requestId").GetGuid() == requestId);
        var pending = await factory.ClientFor(rosa).GetFromJsonAsync<System.Text.Json.JsonElement>("/api/v1/me/access-requests?status=PENDING", Cancellation);
        Assert.Equal(0, pending.GetProperty("total").GetInt32());
    }

    [Fact] // @US009 Listado de consentimientos por estado
    public async Task Should_ListOnlyActiveConsent_When_FilteringByActive()
    {
        var rosa = factory.NewPatient();
        var active = await factory.CreateActiveConsentAsync(factory.NewProfessional("Luis Mendoza"), rosa);
        var expired = await factory.CreateConsentInThePastAsync(factory.NewProfessional("Ana Salas"), rosa, DateTimeOffset.UtcNow.AddDays(-3), hours: 24);
        var revoked = await factory.CreateActiveConsentAsync(factory.NewProfessional("Carlos Ríos"), rosa);
        var rosaClient = factory.ClientFor(rosa);
        Assert.Equal(HttpStatusCode.OK, (await rosaClient.PostAsync($"/api/v1/consents/{revoked}/revoke", null, Cancellation)).StatusCode);

        var activeList = await rosaClient.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/v1/me/consents?status=ACTIVE", Cancellation);
        var expiredList = await rosaClient.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/v1/me/consents?status=EXPIRED", Cancellation);
        var revokedList = await rosaClient.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/v1/me/consents?status=REVOKED", Cancellation);
        var all = await rosaClient.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/v1/me/consents", Cancellation);

        Assert.Equal([active], activeList.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("consentId").GetGuid()));
        Assert.Equal([expired], expiredList.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("consentId").GetGuid()));
        Assert.Equal([revoked], revokedList.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("consentId").GetGuid()));
        Assert.Equal(3, all.GetProperty("total").GetInt32());
        Assert.Equal(1, all.GetProperty("page").GetInt32());
    }

    [Fact]
    public async Task Should_RejectFilter_When_StatusIsUnknown()
    {
        var rosa = factory.NewPatient();

        var response = await factory.ClientFor(rosa).GetAsync("/api/v1/me/consents?status=VIGENTE", Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact] // @US010 Revocación de un consentimiento
    public async Task Should_RevokeAndKeepHistory_When_PatientRevokes()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        var consentId = await factory.CreateActiveConsentAsync(luis, rosa);
        await using var events = await EventCapture.StartAsync(factory);

        var response = await factory.ClientFor(rosa).PostAsync($"/api/v1/consents/{consentId}/revoke", null, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var consent = await response.ReadJsonAsync();
        Assert.Equal("REVOKED", consent.GetProperty("status").GetString());
        Assert.NotEqual(System.Text.Json.JsonValueKind.Null, consent.GetProperty("revokedAt").ValueKind);
        await events.WaitForAsync("ConsentRevokedEvent", payload => payload.GetProperty("consentId").GetGuid() == consentId);
        var history = await factory.ClientFor(rosa).GetFromJsonAsync<System.Text.Json.JsonElement>($"/api/v1/me/consents/{consentId}/history", Cancellation);
        Assert.Equal(3, history.GetArrayLength());
    }

    [Fact] // @US010 Revocación repetida
    public async Task Should_ConflictWithoutNewEvent_When_RevokedTwice()
    {
        var rosa = factory.NewPatient();
        var consentId = await factory.CreateActiveConsentAsync(factory.NewProfessional(), rosa);
        var client = factory.ClientFor(rosa);
        await client.PostAsync($"/api/v1/consents/{consentId}/revoke", null, Cancellation);

        var second = await client.PostAsync($"/api/v1/consents/{consentId}/revoke", null, Cancellation);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("El consentimiento ya está revocado.", (await second.ReadJsonAsync()).GetProperty("detail").GetString());
        Assert.Equal(1, await CountEventsAsync(consentId, "REVOKED"));
    }

    [Fact]
    public async Task Should_Forbid_When_AnotherPatientRevokes()
    {
        var rosa = factory.NewPatient();
        var consentId = await factory.CreateActiveConsentAsync(factory.NewProfessional(), rosa);

        var response = await factory.ClientFor(factory.NewPatient("Pedro Ramos")).PostAsync($"/api/v1/consents/{consentId}/revoke", null, Cancellation);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact] // @US011 Historial de un consentimiento
    public async Task Should_ShowRequestedGrantedRevokedInOrder_When_PatientReadsHistory()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        var consentId = await factory.CreateActiveConsentAsync(luis, rosa);
        await factory.ClientFor(rosa).PostAsync($"/api/v1/consents/{consentId}/revoke", null, Cancellation);

        var history = await factory.ClientFor(rosa).GetFromJsonAsync<System.Text.Json.JsonElement>($"/api/v1/me/consents/{consentId}/history", Cancellation);

        var items = history.EnumerateArray().ToList();
        Assert.Equal(["REQUESTED", "GRANTED", "REVOKED"], items.Select(e => e.GetProperty("type").GetString()));
        Assert.Equal(["Luis Mendoza", "Rosa Huamán", "Rosa Huamán"], items.Select(e => e.GetProperty("actor").GetProperty("fullName").GetString()));
        Assert.True(items.Select(e => e.GetProperty("occurredAt").GetDateTimeOffset()).SequenceEqual(
            items.Select(e => e.GetProperty("occurredAt").GetDateTimeOffset()).Order()));
        Assert.Equal(4, items[1].GetProperty("scope").GetArrayLength());
    }

    [Fact]
    public async Task Should_RecordExpiredEvent_When_ExpirationJobRuns()
    {
        var rosa = factory.NewPatient();
        var consentId = await factory.CreateConsentInThePastAsync(factory.NewProfessional(), rosa, DateTimeOffset.UtcNow.AddHours(-3), hours: 1);
        await using var events = await EventCapture.StartAsync(factory);
        var job = factory.Services.GetServices<IHostedService>().OfType<ConsentExpirationJob>().Single();

        await job.RunOnceAsync(Cancellation);

        Assert.Equal(1, await CountEventsAsync(consentId, "EXPIRED"));
        await events.WaitForAsync("ConsentExpiredEvent", payload => payload.GetProperty("consentId").GetGuid() == consentId);
        var history = await factory.ClientFor(rosa).GetFromJsonAsync<System.Text.Json.JsonElement>($"/api/v1/me/consents/{consentId}/history", Cancellation);
        Assert.Equal("EXPIRED", history.EnumerateArray().Last().GetProperty("type").GetString());
        Assert.Equal("SaludConecta (proceso automático)", history.EnumerateArray().Last().GetProperty("actor").GetProperty("fullName").GetString());
    }

    private async Task<bool> HasEvidenceAsync(EvidenceSubjectType type, Guid subjectId, Guid patientId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ConsentDbContext>().EvidenceEntries
            .AnyAsync(entry => entry.SubjectType == type && entry.SubjectId == subjectId && entry.ChainKey == patientId.ToString(), Cancellation);
    }

    private async Task<int> CountEventsAsync(Guid consentId, string type)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var events = await scope.ServiceProvider.GetRequiredService<ConsentDbContext>().ConsentEvents
            .Where(consentEvent => consentEvent.ConsentId == consentId)
            .ToListAsync(Cancellation);
        return events.Count(consentEvent => consentEvent.Type.ToString() == type);
    }
}
