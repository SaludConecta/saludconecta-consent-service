using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SaludConecta.Consent.Application.AccessRequests;
using SaludConecta.Consent.Application.Consents;

namespace SaludConecta.Consent.IntegrationTests.Infrastructure;

/// <summary>Shortcuts for the consent flow over HTTP, plus a way to create data "in the past".</summary>
public static class ConsentApi
{
    public static readonly string[] SummaryScope = ["ALLERGIES", "CONDITIONS", "MEDICATIONS", "OBSERVATIONS"];

    public static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> RequestAccessAsync(
        this HttpClient professionalClient,
        Guid patientId,
        string[]? scope = null,
        int validityHours = 72,
        string? justification = "Control de hipertensión, revisar medicación actual.") =>
        professionalClient.PostAsJsonAsync(
            "/api/v1/access-requests",
            new { patientId, purpose = "CONSULTATION", scope = scope ?? SummaryScope, validityHours, justification },
            Cancellation);

    public static async Task<Guid> CreatePendingRequestAsync(this ConsentApiFactory factory, TestStaff professional, TestPatient patient, string[]? scope = null, int hours = 72)
    {
        var response = await factory.ClientFor(professional).RequestAccessAsync(patient.PatientId, scope, hours);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadJsonAsync()).GetProperty("requestId").GetGuid();
    }

    /// <summary>Request + grant over HTTP. Returns the consent id.</summary>
    public static async Task<Guid> CreateActiveConsentAsync(this ConsentApiFactory factory, TestStaff professional, TestPatient patient, string[]? scope = null, int hours = 72)
    {
        var requestId = await factory.CreatePendingRequestAsync(professional, patient, scope, hours);
        var granted = await factory.ClientFor(patient).PostAsJsonAsync($"/api/v1/access-requests/{requestId}/grant", new { }, Cancellation);
        Assert.Equal(HttpStatusCode.Created, granted.StatusCode);
        return (await granted.ReadJsonAsync()).GetProperty("consentId").GetGuid();
    }

    /// <summary>
    /// Creates and grants a request as if it had happened at <paramref name="at"/> (handlers run with a fake clock),
    /// e.g. to obtain a consent whose validity already ended.
    /// </summary>
    public static async Task<Guid> CreateConsentInThePastAsync(
        this ConsentApiFactory factory,
        TestStaff professional,
        TestPatient patient,
        DateTimeOffset at,
        int hours,
        string[]? scope = null)
    {
        var clock = new FakeTimeProvider(at);
        await using var scope1 = factory.Services.CreateAsyncScope();
        var create = ActivatorUtilities.CreateInstance<CreateAccessRequestCommandHandler>(scope1.ServiceProvider, clock);
        var request = await create.HandleAsync(
            new CreateAccessRequestCommand(
                professional.AccountId,
                professional.EstablishmentId,
                patient.PatientId,
                "CONSULTATION",
                scope ?? SummaryScope,
                hours,
                "Seguimiento de control previo, revisar resultados."),
            Cancellation);

        await using var scope2 = factory.Services.CreateAsyncScope();
        var grant = ActivatorUtilities.CreateInstance<GrantAccessRequestCommandHandler>(scope2.ServiceProvider, clock);
        var consent = await grant.HandleAsync(new GrantAccessRequestCommand(request.RequestId, patient.PatientId, null, null), Cancellation);
        return consent.ConsentId;
    }

    public static async Task<JsonElement> ReadJsonAsync(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
}

public static class EmergencyApi
{
    public const string Justification = "Paciente inconsciente ingresado por emergencia, sin acompañantes.";

    public static Task<HttpResponseMessage> ActivateEmergencyAccessAsync(
        this HttpClient professionalClient,
        Guid patientId,
        string password = FakeIdentityDirectory.ValidPassword,
        string reason = "UNCONSCIOUS_PATIENT") =>
        System.Net.Http.Json.HttpClientJsonExtensions.PostAsJsonAsync(
            professionalClient,
            "/api/v1/emergency-accesses",
            new { patientId, reason, justification = Justification, password },
            ConsentApi.Cancellation);

    public static async Task<Guid> CreateEmergencyAccessAsync(this ConsentApiFactory factory, TestStaff professional, TestPatient patient)
    {
        var response = await factory.ClientFor(professional).ActivateEmergencyAccessAsync(patient.PatientId);
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadJsonAsync()).GetProperty("emergencyAccessId").GetGuid();
    }
}
