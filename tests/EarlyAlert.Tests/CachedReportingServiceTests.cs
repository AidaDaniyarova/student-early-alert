using EarlyAlert.Application.Reports;
using EarlyAlert.Infrastructure.Reporting;
using Microsoft.Extensions.Caching.Memory;

namespace EarlyAlert.Tests;

public class CachedReportingServiceTests
{
    private sealed class CountingReports : IReportingService
    {
        public int Calls;
        public Task<IReadOnlyList<ModuleAttendanceReportRow>> GetModuleAttendanceAsync(string academicYear, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<ModuleAttendanceReportRow>>([new("CE101", academicYear, 1, 1, 1m, 0, 1)]);
        }
        public Task<IReadOnlyList<ProgrammeRiskReportRow>> GetProgrammeRiskAsync(CancellationToken ct)
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<ProgrammeRiskReportRow>>([]);
        }
    }

    [Fact]
    public async Task Second_call_is_served_from_cache_and_keys_include_the_year()
    {
        var inner = new CountingReports();
        var sut = new CachedReportingService(inner, new MemoryCache(new MemoryCacheOptions()));

        await sut.GetModuleAttendanceAsync("2026-27", default);
        var cached = await sut.GetModuleAttendanceAsync("2026-27", default);
        Assert.Equal(1, inner.Calls);
        Assert.Equal("2026-27", cached[0].ModuleTitle);

        await sut.GetModuleAttendanceAsync("2025-26", default);
        Assert.Equal(2, inner.Calls);
    }
}
