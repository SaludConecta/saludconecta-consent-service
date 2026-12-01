using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.People;

namespace SaludConecta.Consent.Application;

public static class DependencyInjection
{
    /// <summary>Registers every command and query handler of this assembly (scoped).</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var handlerInterfaces = new[] { typeof(ICommandHandler<,>), typeof(IQueryHandler<,>) };
        var types = Assembly.GetExecutingAssembly().GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false });

        foreach (var type in types)
        {
            foreach (var contract in type.GetInterfaces().Where(i =>
                         i.IsGenericType && handlerInterfaces.Contains(i.GetGenericTypeDefinition())))
            {
                services.AddScoped(contract, type);
            }
        }

        services.AddScoped<PeopleResolver>();
        services.AddScoped<Notifications.NotificationOutlet>();
        return services;
    }
}
