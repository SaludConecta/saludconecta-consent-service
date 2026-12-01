using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Integrity;
using SaludConecta.Consent.Domain.Integrity;
using SaludConecta.Consent.Infrastructure.Iam;
using SaludConecta.Consent.Infrastructure.Integrity;
using SaludConecta.Consent.Infrastructure.Messaging;
using SaludConecta.Consent.Infrastructure.Observability;
using SaludConecta.Consent.Infrastructure.Persistence;
using SaludConecta.Consent.Infrastructure.Persistence.Repositories;

namespace SaludConecta.Consent.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
                               ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");

        services.AddDbContext<ConsentDbContext>(options => options.UseNpgsql(connectionString));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ICorrelationContext, CorrelationContext>();
        services.AddMemoryCache();
        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.SectionName));
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        AddIntegrity(services, configuration);

        AddMessaging(services, configuration);
        AddIamClients(services, configuration);
        return services;
    }

    private static void AddIntegrity(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<EvidenceOptions>(configuration.GetSection(EvidenceOptions.SectionName));
        services.AddSingleton<IEvidenceSigner, EcdsaEvidenceSigner>();
        services.AddScoped<EvidenceRecorder>();
        services.AddScoped<IEvidenceRecorder>(provider => provider.GetRequiredService<EvidenceRecorder>());
        services.AddScoped<EvidenceChainWriter>();
        services.AddScoped<IEvidenceEntryRepository, EvidenceEntryRepository>();
    }

    private static void AddMessaging(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));
        services.Configure<OutboxOptions>(configuration.GetSection(OutboxOptions.SectionName));
        services.AddScoped<IIntegrationEventOutbox, OutboxWriter>();
        services.AddSingleton<IEventBusPublisher, RabbitMqEventPublisher>();
        if (configuration.GetValue(OutboxOptions.SectionName + ":DispatcherEnabled", true))
        {
            services.AddHostedService<OutboxDispatcher>();
        }
    }

    private static void AddIamClients(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ServicesOptions>(configuration.GetSection(ServicesOptions.SectionName));
        services.Configure<ServiceClientOptions>(configuration.GetSection(ServiceClientOptions.SectionName));
        services.AddTransient<CorrelationPropagationHandler>();
        services.AddTransient<ServiceAuthenticationHandler>();
        services.AddSingleton<IServiceTokenProvider, ServiceTokenProvider>();

        static void ConfigureIam(IServiceProvider provider, HttpClient client)
        {
            client.BaseAddress = new Uri(provider.GetRequiredService<IOptions<ServicesOptions>>().Value.Iam.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(10);
        }

        services.AddHttpClient(ServiceTokenProvider.HttpClientName, ConfigureIam)
            .AddHttpMessageHandler<CorrelationPropagationHandler>();
        services.AddHttpClient<IIdentityDirectory, IamIdentityDirectory>(ConfigureIam)
            .AddHttpMessageHandler<CorrelationPropagationHandler>()
            .AddHttpMessageHandler<ServiceAuthenticationHandler>();
        services.AddHttpClient<ICredentialVerifier, IamCredentialVerifier>(ConfigureIam)
            .AddHttpMessageHandler<CorrelationPropagationHandler>()
            .AddHttpMessageHandler<ServiceAuthenticationHandler>();
    }
}
