using System.Net;
using SaludConecta.Consent.IntegrationTests.Infrastructure;

namespace SaludConecta.Consent.IntegrationTests;

[Collection(ConsentApiCollection.Name)]
public sealed class HealthTests(ConsentApiFactory factory)
{
    [Fact]
    public async Task Should_ReportHealthy_When_DatabaseIsReachable()
    {
        var response = await factory.CreateClient().GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Should_ServeOpenApiAndSwagger_When_Anonymous()
    {
        var client = factory.CreateClient();

        var openApi = await client.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
        var swagger = await client.GetAsync("/swagger/index.html", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, openApi.StatusCode);
        Assert.Equal(HttpStatusCode.OK, swagger.StatusCode);
    }

    [Fact]
    public async Task Should_EchoCorrelationId_When_HeaderIsSent()
    {
        var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("X-Correlation-Id", "test-correlation-123");

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal("test-correlation-123", response.Headers.GetValues("X-Correlation-Id").Single());
    }
}
