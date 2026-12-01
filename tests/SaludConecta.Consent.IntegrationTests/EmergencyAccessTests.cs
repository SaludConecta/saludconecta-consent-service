using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using SaludConecta.Consent.IntegrationTests.Infrastructure;
using static SaludConecta.Consent.IntegrationTests.Infrastructure.ConsentApi;

namespace SaludConecta.Consent.IntegrationTests;

/// <summary>Scenarios @US035 and @TS021 of features/consent-traceability.feature.</summary>
[Collection(ConsentApiCollection.Name)]
public sealed class EmergencyAccessTests(ConsentApiFactory factory)
{
    [Fact] // @US035 @TS021 Acceso de emergencia válido
    public async Task Should_Grant24HoursFixedScopePendingReview_When_PasswordIsCorrect()
    {
        var luis = factory.NewProfessional();
        var jorge = factory.NewPatientWithoutAccount();
        await using var events = await EventCapture.StartAsync(factory);

        var response = await factory.ClientFor(luis).ActivateEmergencyAccessAsync(jorge.PatientId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal(TimeSpan.FromHours(24), body.GetProperty("endsAt").GetDateTimeOffset() - body.GetProperty("startsAt").GetDateTimeOffset());
        Assert.Equal(["ALLERGIES", "CONDITIONS", "MEDICATIONS", "OBSERVATIONS"], body.GetProperty("scope").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal("PENDING", body.GetProperty("reviewStatus").GetString());
        Assert.Equal("Jorge Quispe", body.GetProperty("patient").GetProperty("fullName").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("reviewedBy").ValueKind);
        var id = body.GetProperty("emergencyAccessId").GetGuid();
        var envelope = await events.WaitForAsync("EmergencyAccessGrantedEvent", payload => payload.GetProperty("emergencyAccessId").GetGuid() == id);
        Assert.Equal(luis.EstablishmentId, envelope.GetProperty("payload").GetProperty("establishmentId").GetGuid());
        Assert.False(envelope.GetProperty("payload").TryGetProperty("justification", out _));
    }

    [Fact] // @US035 Acceso de emergencia sin reautenticación válida
    public async Task Should_RejectAndRecordNothing_When_PasswordIsWrong()
    {
        var luis = factory.NewProfessional(establishment: new(Guid.NewGuid(), "C.S. Pruebas"));
        var admin = factory.NewAdmin(new(luis.EstablishmentId, "C.S. Pruebas"));
        var jorge = factory.NewPatientWithoutAccount();

        var response = await factory.ClientFor(luis).ActivateEmergencyAccessAsync(jorge.PatientId, password: "incorrecta");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var list = await factory.ClientFor(admin, "ADMIN").GetFromJsonAsync<JsonElement>("/api/v1/emergency-accesses", Cancellation);
        Assert.Equal(0, list.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Should_ReportLocked_When_IamLockedTheAccount()
    {
        var luis = factory.NewProfessional();
        factory.Identity.Lock(luis.AccountId);

        var response = await factory.ClientFor(luis).ActivateEmergencyAccessAsync(factory.NewPatientWithoutAccount().PatientId);

        Assert.Equal((HttpStatusCode)423, response.StatusCode);
    }

    [Fact]
    public async Task Should_Forbid_When_PatientActivatesEmergencyAccess()
    {
        var rosa = factory.NewPatient();

        var response = await factory.ClientFor(rosa).ActivateEmergencyAccessAsync(rosa.PatientId);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact] // @TS021 Revisión posterior por el administrador
    public async Task Should_StoreDecisionAndObservation_When_AdminReviews()
    {
        var establishment = new SaludConecta.Consent.Application.Abstractions.EstablishmentReference(Guid.NewGuid(), "C.S. Revisión");
        var luis = factory.NewProfessional(establishment: establishment);
        var admin = factory.NewAdmin(establishment);
        var id = await factory.CreateEmergencyAccessAsync(luis, factory.NewPatientWithoutAccount());
        var adminClient = factory.ClientFor(admin, "ADMIN");

        var pending = await adminClient.GetFromJsonAsync<JsonElement>("/api/v1/emergency-accesses?reviewStatus=PENDING", Cancellation);
        var reviewed = await adminClient.PostAsJsonAsync(
            $"/api/v1/emergency-accesses/{id}/review",
            new { decision = "NOT_JUSTIFIED", observation = "No hay registro de ingreso por emergencia." },
            Cancellation);
        var again = await adminClient.PostAsJsonAsync(
            $"/api/v1/emergency-accesses/{id}/review",
            new { decision = "JUSTIFIED", observation = "Revisión nueva." },
            Cancellation);

        Assert.Equal([id], pending.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("emergencyAccessId").GetGuid()));
        Assert.Equal(HttpStatusCode.OK, reviewed.StatusCode);
        var body = await reviewed.ReadJsonAsync();
        Assert.Equal("NOT_JUSTIFIED", body.GetProperty("reviewStatus").GetString());
        Assert.Equal("No hay registro de ingreso por emergencia.", body.GetProperty("reviewObservation").GetString());
        Assert.Equal(admin.AccountId, body.GetProperty("reviewedBy").GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        var notJustified = await adminClient.GetFromJsonAsync<JsonElement>("/api/v1/emergency-accesses?reviewStatus=NOT_JUSTIFIED", Cancellation);
        Assert.Equal(1, notJustified.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Should_Forbid_When_AdminOfAnotherEstablishmentReviews()
    {
        var luis = factory.NewProfessional();
        var otherAdmin = factory.NewAdmin(TestPeople.HospitalRegional);
        var id = await factory.CreateEmergencyAccessAsync(luis, factory.NewPatientWithoutAccount());

        var response = await factory.ClientFor(otherAdmin, "ADMIN").PostAsJsonAsync(
            $"/api/v1/emergency-accesses/{id}/review",
            new { decision = "JUSTIFIED", observation = "Correcto." },
            Cancellation);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Should_RequireObservation_When_Reviewing()
    {
        var luis = factory.NewProfessional();
        var admin = factory.NewAdmin();
        var id = await factory.CreateEmergencyAccessAsync(luis, factory.NewPatientWithoutAccount());

        var response = await factory.ClientFor(admin, "ADMIN").PostAsJsonAsync(
            $"/api/v1/emergency-accesses/{id}/review",
            new { decision = "JUSTIFIED" },
            Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("observation", out _));
    }
}
