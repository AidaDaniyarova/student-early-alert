namespace EarlyAlert.Application.Reports;

/// <summary>
/// Read-only management information. Implemented with hand-written T-SQL (Dapper) because
/// these are set-based aggregate queries that are clearer and faster in SQL than in LINQ.
/// </summary>
public interface IReportingService
{
    Task<IReadOnlyList<ModuleAttendanceReportRow>> GetModuleAttendanceAsync(string academicYear, CancellationToken ct);
    Task<IReadOnlyList<ProgrammeRiskReportRow>> GetProgrammeRiskAsync(CancellationToken ct);
}

public sealed record ModuleAttendanceReportRow(
    string ModuleCode, string ModuleTitle, int Students, int Sessions, decimal AttendanceRate, int StudentsBelow70, int RankInYear);

public sealed record ProgrammeRiskReportRow(
    string Programme, int YearOfStudy, int Students, int StudentsWithOpenAlerts, int HighAlerts, decimal PercentAtRisk);
