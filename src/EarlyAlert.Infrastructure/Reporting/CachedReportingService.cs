using EarlyAlert.Application.Reports;
using Microsoft.Extensions.Caching.Memory;

namespace EarlyAlert.Infrastructure.Reporting;

/// <summary>
/// Decorator that caches report results for a few minutes. Reports aggregate the whole cohort,
/// are the same for every staff member and only change when the nightly data changes, so a short
/// cache removes almost all of their database load.
/// </summary>
public sealed class CachedReportingService(IReportingService inner, IMemoryCache cache) : IReportingService
{
    public static readonly TimeSpan Duration = TimeSpan.FromMinutes(5);

    public Task<IReadOnlyList<ModuleAttendanceReportRow>> GetModuleAttendanceAsync(string academicYear, CancellationToken ct) =>
        GetOrAddAsync($"reports:module-attendance:{academicYear}", () => inner.GetModuleAttendanceAsync(academicYear, ct));

    public Task<IReadOnlyList<ProgrammeRiskReportRow>> GetProgrammeRiskAsync(CancellationToken ct) =>
        GetOrAddAsync("reports:programme-risk", () => inner.GetProgrammeRiskAsync(ct));

    private async Task<T> GetOrAddAsync<T>(string key, Func<Task<T>> factory) =>
        (await cache.GetOrCreateAsync(key, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = Duration;
            return factory();
        }))!;
}
