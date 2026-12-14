using EarlyAlert.Application.Abstractions;
using EarlyAlert.Domain.Entities;
using EarlyAlert.Domain.Risk;
using Microsoft.EntityFrameworkCore;

namespace EarlyAlert.Application.Alerts;

/// <summary>
/// Re-evaluates every active student against the risk rules and keeps alerts in step:
/// new flags raise alerts, changed flags update the open alert, and flags that no longer
/// fire are resolved automatically. One open alert per student per rule.
/// </summary>
public sealed record RunRiskAssessmentCommand : ICommand<RiskAssessmentSummary>;

public sealed record RiskAssessmentSummary(int StudentsEvaluated, int Raised, int Updated, int AutoResolved);

public sealed class RunRiskAssessmentHandler(IApplicationDbContext db, RiskEngine engine, IClock clock)
    : ICommandHandler<RunRiskAssessmentCommand, RiskAssessmentSummary>
{
    private const int BatchSize = 200;

    public async Task<RiskAssessmentSummary> HandleAsync(RunRiskAssessmentCommand command, CancellationToken ct)
    {
        var today = clock.Today;
        int evaluated = 0, raised = 0, updated = 0, resolved = 0;

        var studentIds = await db.Students.Where(s => s.IsActive).OrderBy(s => s.Id).Select(s => s.Id).ToListAsync(ct);

        foreach (var batch in studentIds.Chunk(BatchSize))
        {
            var snapshots = await LoadSnapshotsAsync(batch, ct);
            var openAlerts = await db.Alerts
                .Where(a => batch.Contains(a.StudentId) && a.Status != AlertStatus.Resolved)
                .ToListAsync(ct);

            foreach (var snapshot in snapshots)
            {
                evaluated++;
                // A rule can fire more than once (e.g. absences in two modules); keep one alert per rule
                // with the highest severity and every reason, so tutors see the whole picture in one place.
                var flags = engine.Evaluate(snapshot, today)
                    .GroupBy(f => f.RuleCode)
                    .ToDictionary(g => g.Key, g => new RiskFlag(
                        g.Key, g.Max(f => f.Severity), string.Join(" ", g.Select(f => f.Reason))));
                var existing = openAlerts.Where(a => a.StudentId == snapshot.StudentId).ToList();

                foreach (var alert in existing)
                {
                    if (flags.Remove(alert.RuleCode, out var flag))
                    {
                        if (alert.Reason != flag.Reason || alert.Severity != flag.Severity)
                        {
                            alert.Reason = flag.Reason;
                            alert.Severity = flag.Severity;
                            updated++;
                        }
                    }
                    else
                    {
                        alert.Status = AlertStatus.Resolved;
                        alert.ResolvedAtUtc = clock.UtcNow;
                        resolved++;
                    }
                }

                foreach (var flag in flags.Values)
                {
                    db.Alerts.Add(new Alert
                    {
                        StudentId = snapshot.StudentId,
                        RuleCode = flag.RuleCode,
                        Severity = flag.Severity,
                        Reason = flag.Reason,
                        RaisedAtUtc = clock.UtcNow
                    });
                    raised++;
                }
            }

            await db.SaveChangesAsync(ct);
        }

        return new RiskAssessmentSummary(evaluated, raised, updated, resolved);
    }

    private async Task<List<StudentRiskSnapshot>> LoadSnapshotsAsync(int[] studentIds, CancellationToken ct)
    {
        // Two flat projections instead of one deep Include: far fewer columns and no cartesian explosion.
        var attendance = await db.AttendanceRecords.AsNoTracking()
            .Where(a => studentIds.Contains(a.Enrolment.StudentId))
            .Select(a => new { a.Enrolment.StudentId, a.Enrolment.Module.Code, a.SessionDate, a.Status })
            .ToListAsync(ct);

        var assessments = await db.Submissions.AsNoTracking()
            .Where(s => studentIds.Contains(s.StudentId))
            .Select(s => new
            {
                s.StudentId, s.Assessment.Module.Code, s.Assessment.Title, s.Assessment.DueDate,
                Submitted = s.SubmittedAtUtc != null, s.Mark
            })
            .ToListAsync(ct);

        var attendanceByStudent = attendance.ToLookup(a => a.StudentId);
        var assessmentsByStudent = assessments.ToLookup(a => a.StudentId);

        return studentIds.Select(id => new StudentRiskSnapshot(
            id,
            attendanceByStudent[id]
                .GroupBy(a => a.Code)
                .Select(g => new ModuleAttendance(g.Key, g.Select(a => (a.SessionDate, a.Status)).ToList()))
                .ToList(),
            assessmentsByStudent[id]
                .Select(a => new AssessmentOutcome(a.Code, a.Title, a.DueDate, a.Submitted, a.Mark))
                .ToList()))
            .ToList();
    }
}
