using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using SaludConecta.Consent.Application.Abstractions;

namespace SaludConecta.Consent.IntegrationTests.Infrastructure;

/// <summary>The API with its database unreachable: the audit store "is not available" (TS016 E02).</summary>
public sealed class UnavailableDatabaseFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", "Host=127.0.0.1;Port=1;Database=consent_db;Username=consent_user;Password=x;Timeout=2");
        builder.UseSetting("Database:MigrateOnStartup", "false");
        builder.UseSetting("Outbox:DispatcherEnabled", "false");
        builder.UseSetting("Consumers:Enabled", "false");
        builder.UseSetting("ConsentExpiration:Enabled", "false");
        builder.UseSetting("Evidence:AllowGeneratedLocalKey", "true");
        builder.UseSetting("Evidence:LocalKeyPath", Path.Combine(Path.GetTempPath(), $"consent-it-{Guid.NewGuid():N}", "evidence.pem"));
        builder.ConfigureServices(services =>
        {
            var identity = new FakeIdentityDirectory();
            services.RemoveAll<IIdentityDirectory>();
            services.RemoveAll<ICredentialVerifier>();
            services.AddSingleton<IIdentityDirectory>(identity);
            services.AddSingleton<ICredentialVerifier>(identity);
            var configuration = new OpenIdConnectConfiguration();
            configuration.SigningKeys.Add(TestJwt.SigningKey);
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration));
        });
    }
}
