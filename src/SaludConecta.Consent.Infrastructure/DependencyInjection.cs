using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Consents;
using SaludConecta.Consent.Application.IntegrationEvents;
using SaludConecta.Consent.Application.Integrity;
using SaludConecta.Consent.Application.Notifications;
using SaludConecta.Consent.Application.Professionals;
using SaludConecta.Consent.Domain.Audit;
using SaludConecta.Consent.Domain.Consents;
using SaludConecta.Consent.Domain.Emergency;
using SaludConecta.Consent.Domain.Integrity;
using SaludConecta.Consent.Domain.Notifications;
using SaludConecta.Consent.Domain.Professionals;
using SaludConecta.Consent.Infrastructure.Blockchain;
using SaludConecta.Consent.Infrastructure.Iam;
using SaludConecta.Consent.Infrastructure.Integrity;
using SaludConecta.Consent.Infrastructure.Jobs;
using SaludConecta.Consent.Infrastructure.Messaging;
using SaludConecta.Consent.Infrastructure.Notifications;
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
        AddConsents(services, configuration);

        AddMessaging(services, configuration);
        AddIamClients(services, configuration);
        return services;
    }

    private static void AddConsents(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<AccessRequestRepository>();
        services.AddScoped<IAccessRequestRepository>(provider => provider.GetRequiredService<AccessRequestRepository>());
        services.AddScoped<IAccessRequestQueries>(provider => provider.GetRequiredService<AccessRequestRepository>());
        services.AddScoped<IConsentEventStore, ConsentEventStore>();
        services.AddScoped<IConsentRepository, ConsentRepository>();
        services.AddScoped<IConsentReadModel, ConsentReadModel>();
        services.AddScoped<IEmergencyAccessRepository, EmergencyAccessRepository>();
        services.AddScoped<IAccessRecordRepository, AccessRecordRepository>();
        services.AddScoped<IProfessionalDeactivationRepository, ProfessionalDeactivationRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IDeviceRegistrationRepository, DeviceRegistrationRepository>();
        services.AddSingleton(configuration.GetSection(NotificationSettings.SectionName).Get<NotificationSettings>() ?? new NotificationSettings());
        var firebase = configuration.GetSection(FirebaseOptions.SectionName).Get<FirebaseOptions>() ?? new FirebaseOptions();
        if (string.IsNullOrWhiteSpace(firebase.CredentialsPath))
        {
            services.AddSingleton<IPushNotificationSender, DisabledPushNotificationSender>();
        }
        else
        {
            services.AddSingleton(firebase);
            services.AddSingleton<IPushNotificationSender, FirebasePushNotificationSender>();
        }
        services.Configure<ConsentExpirationOptions>(configuration.GetSection(ConsentExpirationOptions.SectionName));
        if (configuration.GetValue(ConsentExpirationOptions.SectionName + ":Enabled", true))
        {
            services.AddHostedService<ConsentExpirationJob>();
        }
    }

    private static void AddIntegrity(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<EvidenceOptions>(configuration.GetSection(EvidenceOptions.SectionName));
        services.AddSingleton<IEvidenceSigner, EcdsaEvidenceSigner>();
        services.AddScoped<EvidenceRecorder>();
        services.AddScoped<IEvidenceRecorder>(provider => provider.GetRequiredService<EvidenceRecorder>());
        services.AddScoped<EvidenceChainWriter>();
        services.AddScoped<IEvidenceEntryRepository, EvidenceEntryRepository>();
        services.AddScoped<IAnchorRepository, AnchorRepository>();
        var anchoring = configuration.GetSection(AnchoringOptions.SectionName).Get<AnchoringOptions>() ?? new AnchoringOptions();
        services.AddSingleton(anchoring);
        if (anchoring.IsConfigured)
        {
            services.AddSingleton<IAnchoringLedger, NethereumAnchoringLedger>();
            if (anchoring.Enabled)
            {
                services.AddHostedService<BlockchainAnchoringJob>();
            }
        }
        else
        {
            services.AddSingleton<IAnchoringLedger, UnconfiguredAnchoringLedger>();
        }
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

        services.Configure<ConsumerOptions>(configuration.GetSection(ConsumerOptions.SectionName));
        services.AddEventSubscription<ProfessionalDeactivatedPayload>(
            "ProfessionalDeactivatedEvent",
            (provider, payload, _, cancellationToken) => provider
                .GetRequiredService<ICommandHandler<RecordProfessionalDeactivationCommand, Unit>>()
                .HandleAsync(new RecordProfessionalDeactivationCommand(payload.AccountId, payload.EstablishmentId, payload.DeactivatedAt), cancellationToken));
        services.AddNotificationSubscriptions();
        if (configuration.GetValue(ConsumerOptions.SectionName + ":Enabled", true))
        {
            services.AddHostedService<RabbitMqConsumerHost>();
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
