using EarlyAlert.Application.Abstractions;
using EarlyAlert.Application.Alerts;

namespace EarlyAlert.Web.Background;

/// <summary>Runs the risk assessment shortly after start-up and then on a fixed interval.</summary>
public sealed class RiskAssessmentWorker(IServiceScopeFactory scopes, IConfiguration config, ILogger<RiskAssessmentWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(config.GetValue("RiskAssessment:IntervalMinutes", 360));
        using var timer = new PeriodicTimer(interval);

        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();
                var started = System.Diagnostics.Stopwatch.GetTimestamp();
                var summary = await dispatcher.SendAsync(new RunRiskAssessmentCommand(), stoppingToken);
                logger.LogInformation(
                    "Risk assessment: {Evaluated} students, {Raised} raised, {Updated} updated, {Resolved} auto-resolved in {ElapsedMs:0} ms",
                    summary.StudentsEvaluated, summary.Raised, summary.Updated, summary.AutoResolved,
                    System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Never let one failed run stop future runs; the failure is visible in logs and health monitoring.
                logger.LogError(ex, "Risk assessment run failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
