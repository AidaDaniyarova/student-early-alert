using EarlyAlert.Application.Abstractions;
using EarlyAlert.Domain.Risk;
using Microsoft.Extensions.DependencyInjection;

namespace EarlyAlert.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IDispatcher, Dispatcher>();
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton(RiskEngine.Default());

        // Register every command and query handler in this assembly.
        var handlerInterfaces = new[] { typeof(ICommandHandler<,>), typeof(IQueryHandler<,>) };
        foreach (var type in typeof(DependencyInjection).Assembly.GetTypes().Where(t => t is { IsAbstract: false, IsInterface: false }))
        {
            foreach (var iface in type.GetInterfaces().Where(i => i.IsGenericType && handlerInterfaces.Contains(i.GetGenericTypeDefinition())))
                services.AddScoped(iface, type);
        }

        return services;
    }
}
