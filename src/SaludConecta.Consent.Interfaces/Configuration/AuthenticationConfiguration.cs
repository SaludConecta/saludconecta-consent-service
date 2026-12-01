using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using SaludConecta.Consent.Interfaces.Security;

namespace SaludConecta.Consent.Interfaces.Configuration;

/// <summary>Auth__Issuer / Auth__Audience / Auth__JwksUrl (local-env convention).</summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public string Issuer { get; set; } = "saludconecta-iam";

    public string Audience { get; set; } = "saludconecta-api";

    public string JwksUrl { get; set; } = "http://localhost:5101/.well-known/jwks.json";
}

public static class AuthenticationConfiguration
{
    /// <summary>
    /// Validates the RS256 JWTs issued by IAM with the keys of its JWKS endpoint (defense in depth: the gateway
    /// validates them too). Unknown key ids trigger a refresh of the key set.
    /// </summary>
    public static IServiceCollection AddConsentAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.SectionName));
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        services
            .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<AuthOptions>>((options, authOptions) =>
            {
                var auth = authOptions.Value;
                options.MapInboundClaims = false;
                options.RequireHttpsMetadata = false;
                options.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
                    auth.JwksUrl,
                    new JwksConfigurationRetriever(),
                    new HttpDocumentRetriever { RequireHttps = false })
                {
                    AutomaticRefreshInterval = TimeSpan.FromHours(1),
                    RefreshInterval = TimeSpan.FromSeconds(30),
                };
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = auth.Issuer,
                    ValidAudience = auth.Audience,
                    ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                    NameClaimType = ConsentClaimTypes.Subject,
                    RoleClaimType = ConsentClaimTypes.Role,
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
            });

        var authenticatedUser = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireRole(Roles.Patient, Roles.Professional, Roles.Admin)
            .Build();

        // Endpoints without explicit metadata require an end-user token (secure by default).
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(authenticatedUser)
            .AddPolicy(AuthorizationPolicies.AuthenticatedUser, authenticatedUser)
            .AddPolicy(AuthorizationPolicies.Patient, policy => policy.RequireAuthenticatedUser().RequireRole(Roles.Patient))
            .AddPolicy(AuthorizationPolicies.Professional, policy => policy.RequireAuthenticatedUser().RequireRole(Roles.Professional))
            .AddPolicy(AuthorizationPolicies.Admin, policy => policy.RequireAuthenticatedUser().RequireRole(Roles.Admin))
            .AddPolicy(AuthorizationPolicies.ProfessionalOrPatient, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(Roles.Professional, Roles.Patient))
            .AddPolicy(AuthorizationPolicies.Service, policy => policy.RequireAuthenticatedUser().RequireRole(Roles.Service));

        return services;
    }

    /// <summary>Reads a bare JWKS document (IAM exposes no OpenID discovery document).</summary>
    private sealed class JwksConfigurationRetriever : IConfigurationRetriever<OpenIdConnectConfiguration>
    {
        public async Task<OpenIdConnectConfiguration> GetConfigurationAsync(
            string address,
            IDocumentRetriever retriever,
            CancellationToken cancel)
        {
            var document = await retriever.GetDocumentAsync(address, cancel);
            var configuration = new OpenIdConnectConfiguration { JsonWebKeySet = new JsonWebKeySet(document) };
            foreach (var key in configuration.JsonWebKeySet.GetSigningKeys())
            {
                configuration.SigningKeys.Add(key);
            }

            return configuration;
        }
    }
}
