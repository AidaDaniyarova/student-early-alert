using EarlyAlert.Application.Abstractions;
using EarlyAlert.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EarlyAlert.Application.Dashboard;

/// <summary>Open alerts for a tutor's tutees (or the whole cohort when TutorId is null).</summary>
public sealed record GetTutorDashboardQuery(string? TutorId, AlertSeverity? MinimumSeverity = null, int Take = 50) : IQuery<TutorDashboard>;

public sealed record TutorDashboard(int Students, int StudentsAtRisk, int High, int Medium, int Low, int MatchingAlerts, IReadOnlyList<DashboardAlert> Alerts);

public sealed record DashboardAlert(
    int AlertId, int StudentId, string StudentNumber, string StudentName, string RuleCode,
    AlertSeverity Severity, AlertStatus Status, string Reason, DateTime RaisedAtUtc);

public sealed class GetTutorDashboardHandler(IApplicationDbContext db) : IQueryHandler<GetTutorDashboardQuery, TutorDashboard>
{
    public async Task<TutorDashboard> HandleAsync(GetTutorDashboardQuery query, CancellationToken ct)
    {
        var students = db.Students.AsNoTracking().Where(s => s.IsActive);
        if (query.TutorId is not null)
            students = students.Where(s => s.PersonalTutorId == query.TutorId);

        var open = db.Alerts.AsNoTracking()
            .Where(a => a.Status != AlertStatus.Resolved && students.Any(s => s.Id == a.StudentId));

        var counts = await open.GroupBy(a => a.Severity).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        int Count(AlertSeverity s) => counts.FirstOrDefault(c => c.Key == s)?.Count ?? 0;

        var filtered = query.MinimumSeverity is { } min ? open.Where(a => a.Severity >= min) : open;
        var alerts = await filtered
            .OrderByDescending(a => a.Severity).ThenBy(a => a.Status).ThenByDescending(a => a.RaisedAtUtc)
            .Take(Math.Clamp(query.Take, 1, 500))
            .Select(a => new DashboardAlert(a.Id, a.StudentId, a.Student.StudentNumber,
                a.Student.FirstName + " " + a.Student.LastName, a.RuleCode, a.Severity, a.Status, a.Reason, a.RaisedAtUtc))
            .ToListAsync(ct);

        return new TutorDashboard(
            await students.CountAsync(ct),
            await open.Select(a => a.StudentId).Distinct().CountAsync(ct),
            Count(AlertSeverity.High), Count(AlertSeverity.Medium), Count(AlertSeverity.Low),
            counts.Where(c => query.MinimumSeverity is null || c.Key >= query.MinimumSeverity).Sum(c => c.Count),
            alerts);
    }
}
