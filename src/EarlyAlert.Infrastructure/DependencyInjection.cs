using EarlyAlert.Application.Abstractions;
using EarlyAlert.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EarlyAlert.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var connectionString = config.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(5)));
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        // Identity itself is registered by the web host (it owns the UI); stores live in AppDbContext.
        services.AddScoped<DemoDataSeeder>();
        services.AddMemoryCache();
        services.AddScoped<Reporting.DapperReportingService>();
        services.AddScoped<EarlyAlert.Application.Reports.IReportingService>(sp => new Reporting.CachedReportingService(
            sp.GetRequiredService<Reporting.DapperReportingService>(),
            sp.GetRequiredService<Microsoft.Extensions.Caching.Memory.IMemoryCache>()));
        return services;
    }
}
