using EarlyAlert.Application.Abstractions;
using EarlyAlert.Application.Alerts;
using EarlyAlert.Application.DataProtection;

namespace EarlyAlert.Web.Background;

/// <summary>Runs the risk assessment and the data retention policy shortly after start-up and then on a fixed interval.</summary>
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

                var retentionYears = config.GetValue("DataProtection:RetentionYears", 6);
                var anonymised = await dispatcher.SendAsync(new ApplyRetentionPolicyCommand(retentionYears), stoppingToken);
                if (anonymised > 0)
                    logger.LogInformation("Retention policy: anonymised {Count} former students (older than {Years} years)", anonymised, retentionYears);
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
