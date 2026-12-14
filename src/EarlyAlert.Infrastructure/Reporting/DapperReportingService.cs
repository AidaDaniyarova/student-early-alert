using Dapper;
using EarlyAlert.Application.Reports;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace EarlyAlert.Infrastructure.Reporting;

public sealed class DapperReportingService(IConfiguration config) : IReportingService
{
    private readonly string _connectionString = config.GetConnectionString("DefaultConnection")!;

    // Attendance per module: one pass over attendance per enrolment, then aggregate per module.
    // Authorised absences are excluded from the denominator, matching the LOW_ATTENDANCE rule.
    private const string ModuleAttendanceSql = """
        WITH PerStudent AS (
            SELECT e.ModuleId,
                   e.StudentId,
                   SUM(CASE WHEN a.Status IN (0, 1) THEN 1 ELSE 0 END) AS Attended,
                   SUM(CASE WHEN a.Status <> 3 THEN 1 ELSE 0 END)      AS Counted
            FROM dbo.Enrolments e
            JOIN dbo.AttendanceRecords a ON a.EnrolmentId = e.Id
            GROUP BY e.ModuleId, e.StudentId
        ),
        PerModule AS (
            SELECT m.Code, m.Title, m.AcademicYear,
                   COUNT(*)                                                       AS Students,
                   SUM(ps.Counted)                                                AS Sessions,
                   CAST(SUM(ps.Attended) AS decimal(9,4)) / NULLIF(SUM(ps.Counted), 0) AS AttendanceRate,
                   SUM(CASE WHEN ps.Counted > 0
                             AND CAST(ps.Attended AS decimal(9,4)) / ps.Counted < 0.70 THEN 1 ELSE 0 END) AS StudentsBelow70
            FROM PerStudent ps
            JOIN dbo.Modules m ON m.Id = ps.ModuleId
            WHERE m.AcademicYear = @AcademicYear
            GROUP BY m.Code, m.Title, m.AcademicYear
        )
        SELECT Code AS ModuleCode, Title AS ModuleTitle, Students, Sessions,
               ISNULL(AttendanceRate, 0) AS AttendanceRate, StudentsBelow70,
               CAST(RANK() OVER (PARTITION BY AcademicYear ORDER BY AttendanceRate ASC) AS int) AS RankInYear
        FROM PerModule
        ORDER BY AttendanceRate ASC;
        """;

    private const string ProgrammeRiskSql = """
        SELECT s.Programme,
               s.YearOfStudy,
               COUNT(*) AS Students,
               COUNT(oa.StudentId) AS StudentsWithOpenAlerts,
               ISNULL(SUM(oa.HighAlerts), 0) AS HighAlerts,
               CAST(100.0 * COUNT(oa.StudentId) / COUNT(*) AS decimal(5,1)) AS PercentAtRisk
        FROM dbo.Students s
        LEFT JOIN (
            SELECT a.StudentId,
                   SUM(CASE WHEN a.Severity = 2 THEN 1 ELSE 0 END) AS HighAlerts
            FROM dbo.Alerts a
            WHERE a.Status <> 2            -- not resolved
            GROUP BY a.StudentId
        ) oa ON oa.StudentId = s.Id
        WHERE s.IsActive = 1
        GROUP BY s.Programme, s.YearOfStudy
        ORDER BY PercentAtRisk DESC, s.Programme, s.YearOfStudy;
        """;

    public async Task<IReadOnlyList<ModuleAttendanceReportRow>> GetModuleAttendanceAsync(string academicYear, CancellationToken ct)
    {
        await using var connection = new SqlConnection(_connectionString);
        var rows = await connection.QueryAsync<ModuleAttendanceReportRow>(
            new CommandDefinition(ModuleAttendanceSql, new { AcademicYear = academicYear }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<ProgrammeRiskReportRow>> GetProgrammeRiskAsync(CancellationToken ct)
    {
        await using var connection = new SqlConnection(_connectionString);
        var rows = await connection.QueryAsync<ProgrammeRiskReportRow>(new CommandDefinition(ProgrammeRiskSql, cancellationToken: ct));
        return rows.AsList();
    }
}
