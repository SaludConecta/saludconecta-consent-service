using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.IntegrationTests.Infrastructure;
using static SaludConecta.Consent.IntegrationTests.Infrastructure.ConsentApi;

namespace SaludConecta.Consent.IntegrationTests;

/// <summary>Scenarios @US012, the notification steps of @US007/@US008, and @TS021 overuse.</summary>
[Collection(ConsentApiCollection.Name)]
public sealed class NotificationTests(ConsentApiFactory factory)
{
    [Fact] // @US007 Rosa recibe una notificación de solicitud pendiente
    public async Task Should_NotifyPatientInInboxAndPush_When_AccessIsRequested()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        var rosaClient = factory.ClientFor(rosa);
        var token = $"fcm-{Guid.NewGuid():N}";
        Assert.Equal(HttpStatusCode.NoContent, (await rosaClient.PutAsync($"/api/v1/me/devices/{token}", null, Cancellation)).StatusCode);

        var requestId = await factory.CreatePendingRequestAsync(luis, rosa);

        var notification = await WaitForNotificationAsync(rosaClient, "ACCESS_REQUESTED");
        Assert.Contains(luis.FullName, notification.GetProperty("message").GetString());
        Assert.Equal("ACCESS_REQUEST", notification.GetProperty("link").GetProperty("kind").GetString());
        Assert.Equal(requestId, notification.GetProperty("link").GetProperty("id").GetGuid());
        await EventPublisher.EventuallyAsync(() => Task.FromResult(factory.Push.Sent.Any(push =>
            push.Tokens.Contains(token) && push.Message.Data["linkId"] == requestId.ToString())));
    }

    [Fact] // @US008 Luis recibe una notificación de consentimiento otorgado
    public async Task Should_NotifyProfessional_When_ConsentIsGranted()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();

        var consentId = await factory.CreateActiveConsentAsync(luis, rosa);

        var notification = await WaitForNotificationAsync(factory.ClientFor(luis), "CONSENT_GRANTED");
        Assert.Equal(consentId, notification.GetProperty("link").GetProperty("id").GetGuid());
        Assert.Contains(rosa.FullName, notification.GetProperty("message").GetString());
    }

    [Fact] // @US012 Notificación de revocación al profesional
    public async Task Should_LeaveUnreadRevocationThatCanBeMarkedRead_When_PatientRevokes()
    {
        var luis = factory.NewProfessional();
        var rosa = factory.NewPatient();
        var luisClient = factory.ClientFor(luis);
        var consentId = await factory.CreateActiveConsentAsync(luis, rosa);
        await WaitForNotificationAsync(luisClient, "CONSENT_GRANTED");

        await factory.ClientFor(rosa).PostAsync($"/api/v1/consents/{consentId}/revoke", null, Cancellation);

        var revoked = await WaitForNotificationAsync(luisClient, "CONSENT_REVOKED");
        Assert.False(revoked.GetProperty("read").GetBoolean());
        Assert.Equal(2, await UnreadCountAsync(luisClient));
        var id = revoked.GetProperty("notificationId").GetGuid();

        Assert.Equal(HttpStatusCode.NoContent, (await luisClient.PostAsync($"/api/v1/notifications/{id}/read", null, Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await luisClient.PostAsync($"/api/v1/notifications/{id}/read", null, Cancellation)).StatusCode);

        Assert.Equal(1, await UnreadCountAsync(luisClient));
        var unread = await luisClient.GetFromJsonAsync<JsonElement>("/api/v1/notifications?unread=true", Cancellation);
        Assert.Equal(["CONSENT_GRANTED"], unread.GetProperty("items").EnumerateArray().Select(n => n.GetProperty("type").GetString()));
        var otherUser = factory.ClientFor(factory.NewProfessional());
        Assert.Equal(HttpStatusCode.NotFound, (await otherUser.PostAsync($"/api/v1/notifications/{id}/read", null, Cancellation)).StatusCode);
    }

    [Fact] // @US035 se notifica al paciente y a los administradores
    public async Task Should_NotifyPatientAndEstablishmentAdmins_When_EmergencyAccessIsGranted()
    {
        var establishment = new EstablishmentReference(Guid.NewGuid(), "Hospital de Pruebas");
        var luis = factory.NewProfessional(establishment: establishment);
        var admin = factory.NewAdmin(establishment);
        var otherAdmin = factory.NewAdmin(TestPeople.HospitalRegional);
        var rosa = factory.NewPatient();

        var emergencyId = await factory.CreateEmergencyAccessAsync(luis, rosa);

        var forPatient = await WaitForNotificationAsync(factory.ClientFor(rosa), "EMERGENCY_ACCESS");
        Assert.Contains("Hospital de Pruebas", forPatient.GetProperty("message").GetString());
        var forAdmin = await WaitForNotificationAsync(factory.ClientFor(admin, "ADMIN"), "EMERGENCY_ACCESS");
        Assert.Equal(emergencyId, forAdmin.GetProperty("link").GetProperty("id").GetGuid());
        var otherInbox = await factory.ClientFor(otherAdmin, "ADMIN").GetFromJsonAsync<JsonElement>("/api/v1/notifications", Cancellation);
        Assert.DoesNotContain(otherInbox.GetProperty("items").EnumerateArray(), n => n.GetProperty("link").GetProperty("id").GetGuid() == emergencyId);
    }

    [Fact] // @TS021 Uso excesivo del acceso de emergencia
    public async Task Should_NotifyOveruse_When_FourthEmergencyAccessIn24Hours()
    {
        var establishment = new EstablishmentReference(Guid.NewGuid(), "C.S. Uso Excesivo");
        var luis = factory.NewProfessional(establishment: establishment);
        var adminClient = factory.ClientFor(factory.NewAdmin(establishment), "ADMIN");
        for (var i = 0; i < 3; i++)
        {
            await factory.CreateEmergencyAccessAsync(luis, factory.NewPatientWithoutAccount());
        }

        await EventPublisher.EventuallyAsync(async () => (await TypesAsync(adminClient)).Count(t => t == "EMERGENCY_ACCESS") == 3);
        Assert.DoesNotContain("EMERGENCY_OVERUSE", await TypesAsync(adminClient));

        var fourth = await factory.CreateEmergencyAccessAsync(luis, factory.NewPatientWithoutAccount());

        var overuse = await WaitForNotificationAsync(adminClient, "EMERGENCY_OVERUSE");
        Assert.Equal(fourth, overuse.GetProperty("link").GetProperty("id").GetGuid());
        Assert.Contains("4 accesos", overuse.GetProperty("message").GetString());
    }

    [Fact] // AlertGeneratedEvent HIGH → profesionales con consentimiento vigente
    public async Task Should_NotifyProfessionalsWithActiveConsent_When_HighPriorityAlertIsGenerated()
    {
        var luis = factory.NewProfessional();
        var stranger = factory.NewProfessional();
        var rosa = factory.NewPatient();
        await factory.CreateActiveConsentAsync(luis, rosa);
        var lowAlert = Guid.NewGuid();
        var highAlert = Guid.NewGuid();

        await factory.PublishAsync("AlertGeneratedEvent", "alert-generated", new { alertId = lowAlert, patientId = rosa.PatientId, ruleId = "R1", ruleVersion = 1, priority = "LOW" });
        await factory.PublishAsync("AlertGeneratedEvent", "alert-generated", new { alertId = highAlert, patientId = rosa.PatientId, ruleId = "R1", ruleVersion = 1, priority = "HIGH" });

        var alert = await WaitForNotificationAsync(factory.ClientFor(luis), "HIGH_PRIORITY_ALERT");
        Assert.Equal(highAlert, alert.GetProperty("link").GetProperty("id").GetGuid());
        Assert.Equal(1, (await TypesAsync(factory.ClientFor(luis))).Count(t => t == "HIGH_PRIORITY_ALERT"));
        Assert.Empty(await TypesAsync(factory.ClientFor(stranger)));
    }

    [Fact]
    public async Task Should_AllowOnlyPatients_When_RegisteringDevices()
    {
        var rosa = factory.NewPatient();
        var token = $"fcm-{Guid.NewGuid():N}";

        var professional = await factory.ClientFor(factory.NewProfessional()).PutAsync($"/api/v1/me/devices/{token}", null, Cancellation);
        var anonymous = await factory.CreateClient().PutAsync($"/api/v1/me/devices/{token}", null, Cancellation);
        var deleted = await factory.ClientFor(rosa).DeleteAsync($"/api/v1/me/devices/{token}", Cancellation);

        Assert.Equal(HttpStatusCode.Forbidden, professional.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    private static async Task<JsonElement> WaitForNotificationAsync(HttpClient client, string type)
    {
        JsonElement found = default;
        await EventPublisher.EventuallyAsync(async () =>
        {
            var page = await client.GetFromJsonAsync<JsonElement>("/api/v1/notifications", Cancellation);
            var match = page.GetProperty("items").EnumerateArray().Where(n => n.GetProperty("type").GetString() == type).ToList();
            if (match.Count == 0)
            {
                return false;
            }

            found = match[0];
            return true;
        });
        return found;
    }

    private static async Task<IReadOnlyList<string?>> TypesAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/v1/notifications?size=100", Cancellation))
        .GetProperty("items").EnumerateArray().Select(n => n.GetProperty("type").GetString()).ToList();

    private static async Task<int> UnreadCountAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/v1/notifications/unread-count", Cancellation)).GetProperty("unread").GetInt32();
}
