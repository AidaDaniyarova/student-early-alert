using EarlyAlert.Domain.Entities;

namespace EarlyAlert.Domain.Risk;

/// <summary>Flags a run of unauthorised absences in a row within one module.</summary>
public sealed class ConsecutiveAbsenceRule(int threshold = 3) : IRiskRule
{
    public string Code => "CONSECUTIVE_ABSENCE";

    public IEnumerable<RiskFlag> Evaluate(StudentRiskSnapshot snapshot, DateOnly today)
    {
        foreach (var module in snapshot.Attendance)
        {
            var run = 0;
            var longest = 0;
            foreach (var session in module.Sessions.Where(s => s.Date <= today).OrderBy(s => s.Date))
            {
                if (session.Status == AttendanceStatus.AuthorisedAbsence) continue; // does not break or extend a run
                run = session.Status == AttendanceStatus.Absent ? run + 1 : 0;
                longest = Math.Max(longest, run);
            }

            if (longest >= threshold)
            {
                var severity = longest >= threshold * 2 ? AlertSeverity.High : AlertSeverity.Medium;
                yield return new RiskFlag(Code, severity,
                    $"{longest} unauthorised absences in a row in {module.ModuleCode}.");
            }
        }
    }
}

/// <summary>Flags overall attendance below the expected rate. Authorised absences are excluded.</summary>
public sealed class LowAttendanceRule(decimal warnBelow = 0.70m, decimal highBelow = 0.50m, int minimumSessions = 6) : IRiskRule
{
    public string Code => "LOW_ATTENDANCE";

    public IEnumerable<RiskFlag> Evaluate(StudentRiskSnapshot snapshot, DateOnly today)
    {
        var counted = snapshot.Attendance
            .SelectMany(m => m.Sessions)
            .Where(s => s.Date <= today && s.Status != AttendanceStatus.AuthorisedAbsence)
            .ToList();

        if (counted.Count < minimumSessions) yield break;

        var attended = counted.Count(s => s.Status is AttendanceStatus.Present or AttendanceStatus.Late);
        var rate = (decimal)attended / counted.Count;

        if (rate < warnBelow)
        {
            var severity = rate < highBelow ? AlertSeverity.High : AlertSeverity.Medium;
            yield return new RiskFlag(Code, severity, $"Attendance is {rate * 100:0}% across {counted.Count} sessions.");
        }
    }
}

/// <summary>Flags assessments whose deadline has passed without a submission.</summary>
public sealed class MissedSubmissionRule : IRiskRule
{
    public string Code => "MISSED_SUBMISSION";

    public IEnumerable<RiskFlag> Evaluate(StudentRiskSnapshot snapshot, DateOnly today)
    {
        var missed = snapshot.Assessments.Where(a => !a.Submitted && a.DueDate < today).ToList();
        if (missed.Count == 0) yield break;

        var severity = missed.Count > 1 ? AlertSeverity.High : AlertSeverity.Medium;
        var list = string.Join(", ", missed.Select(a => $"{a.ModuleCode} {a.Title}"));
        yield return new RiskFlag(Code, severity, $"{missed.Count} missed submission(s): {list}.");
    }
}

/// <summary>Flags marked work below the UK undergraduate pass mark.</summary>
public sealed class LowMarkRule(decimal passMark = 40m) : IRiskRule
{
    public string Code => "LOW_MARK";

    public IEnumerable<RiskFlag> Evaluate(StudentRiskSnapshot snapshot, DateOnly today)
    {
        var failed = snapshot.Assessments.Where(a => a.Mark is { } m && m < passMark).ToList();
        if (failed.Count == 0) yield break;

        var severity = failed.Count > 1 ? AlertSeverity.High : AlertSeverity.Medium;
        var list = string.Join(", ", failed.Select(a => $"{a.ModuleCode} {a.Title} ({a.Mark:0})"));
        yield return new RiskFlag(Code, severity, $"Below pass mark: {list}.");
    }
}
