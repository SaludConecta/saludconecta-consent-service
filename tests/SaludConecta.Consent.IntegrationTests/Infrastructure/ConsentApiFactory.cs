using System.Globalization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Integrity;
using SaludConecta.Consent.Application.Notifications;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace SaludConecta.Consent.IntegrationTests.Infrastructure;

/// <summary>Runs the API against real PostgreSQL and RabbitMQ containers (Testcontainers). IAM is replaced by a fake.</summary>
public sealed class ConsentApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string RabbitUser = "saludconecta";
    public const string RabbitPassword = "saludconecta_test";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16")
        .WithDatabase("consent_db")
        .WithUsername("consent_user")
        .WithPassword("consent_test")
        .Build();

    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:4-management")
        .WithUsername(RabbitUser)
        .WithPassword(RabbitPassword)
        .Build();

    public FakeIdentityDirectory Identity { get; } = new();

    public PushCapture Push { get; } = new();

    public InMemoryAnchoringLedger Ledger { get; } = new();

    public string RabbitHost => _rabbitMq.Hostname;

    public int RabbitPort => _rabbitMq.GetMappedPublicPort(5672);

    public string ConnectionString => _postgres.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbitMq.StartAsync());
        _ = Services; // Starts the host: migrations, consumers and workers.
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        await _rabbitMq.DisposeAsync();
    }

    public HttpClient CreateClientWithToken(string token)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", _postgres.GetConnectionString());
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("RabbitMq:Host", _rabbitMq.Hostname);
        builder.UseSetting("RabbitMq:Port", _rabbitMq.GetMappedPublicPort(5672).ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("RabbitMq:Username", RabbitUser);
        builder.UseSetting("RabbitMq:Password", RabbitPassword);
        builder.UseSetting("Outbox:PollingIntervalMilliseconds", "200");
        builder.UseSetting("Auth:JwksUrl", "http://jwks.invalid/.well-known/jwks.json");
        builder.UseSetting("Evidence:AllowGeneratedLocalKey", "true");
        builder.UseSetting("ConsentExpiration:IntervalSeconds", "3600");
        builder.UseSetting("Evidence:LocalKeyPath", Path.Combine(Path.GetTempPath(), $"consent-it-{Guid.NewGuid():N}", "evidence.pem"));

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IIdentityDirectory>();
            services.RemoveAll<ICredentialVerifier>();
            services.AddSingleton<IIdentityDirectory>(Identity);
            services.AddSingleton<ICredentialVerifier>(Identity);
            services.RemoveAll<IPushNotificationSender>();
            services.AddSingleton<IPushNotificationSender>(Push);
            services.RemoveAll<IAnchoringLedger>();
            services.AddSingleton<IAnchoringLedger>(Ledger);

            var configuration = new OpenIdConnectConfiguration();
            configuration.SigningKeys.Add(TestJwt.SigningKey);
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration));
        });
    }
}

[CollectionDefinition(Name)]
public sealed class ConsentApiCollection : ICollectionFixture<ConsentApiFactory>
{
    public const string Name = "Consent API";
}
