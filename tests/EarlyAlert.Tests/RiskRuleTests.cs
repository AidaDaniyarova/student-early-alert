using EarlyAlert.Domain.Entities;
using EarlyAlert.Domain.Risk;

namespace EarlyAlert.Tests;

public class RiskRuleTests
{
    private static readonly DateOnly Today = new(2026, 12, 14);

    private static ModuleAttendance Module(string code, params AttendanceStatus[] statuses) =>
        new(code, statuses.Select((s, i) => (Today.AddDays(-7 * (statuses.Length - i)), s)).ToList());

    private static StudentRiskSnapshot Snapshot(IEnumerable<ModuleAttendance>? attendance = null, IEnumerable<AssessmentOutcome>? assessments = null) =>
        new(1, (attendance ?? []).ToList(), (assessments ?? []).ToList());

    [Fact]
    public void ConsecutiveAbsence_flags_three_in_a_row()
    {
        var s = Snapshot([Module("CE101", AttendanceStatus.Present, AttendanceStatus.Absent, AttendanceStatus.Absent, AttendanceStatus.Absent)]);
        var flag = Assert.Single(new ConsecutiveAbsenceRule().Evaluate(s, Today));
        Assert.Equal(AlertSeverity.Medium, flag.Severity);
        Assert.Contains("CE101", flag.Reason);
    }

    [Fact]
    public void ConsecutiveAbsence_ignores_authorised_absence_and_resets_on_attendance()
    {
        var s = Snapshot([Module("CE101",
            AttendanceStatus.Absent, AttendanceStatus.AuthorisedAbsence, AttendanceStatus.Absent,
            AttendanceStatus.Present, AttendanceStatus.Absent)]);
        Assert.Empty(new ConsecutiveAbsenceRule().Evaluate(s, Today));
    }

    [Fact]
    public void ConsecutiveAbsence_is_high_when_run_doubles_threshold()
    {
        var s = Snapshot([Module("CE101", Enumerable.Repeat(AttendanceStatus.Absent, 6).ToArray())]);
        Assert.Equal(AlertSeverity.High, Assert.Single(new ConsecutiveAbsenceRule().Evaluate(s, Today)).Severity);
    }

    [Theory]
    [InlineData(10, 0, null)]                 // 100%
    [InlineData(7, 3, null)]                  // 70% is on the line, not below
    [InlineData(6, 4, AlertSeverity.Medium)]  // 60%
    [InlineData(4, 6, AlertSeverity.High)]    // 40%
    public void LowAttendance_uses_rate_bands(int present, int absent, AlertSeverity? expected)
    {
        var statuses = Enumerable.Repeat(AttendanceStatus.Present, present).Concat(Enumerable.Repeat(AttendanceStatus.Absent, absent)).ToArray();
        var flags = new LowAttendanceRule().Evaluate(Snapshot([Module("CE101", statuses)]), Today).ToList();
        Assert.Equal(expected, flags.SingleOrDefault()?.Severity);
    }

    [Fact]
    public void LowAttendance_needs_minimum_sessions()
    {
        var s = Snapshot([Module("CE101", AttendanceStatus.Absent, AttendanceStatus.Absent)]);
        Assert.Empty(new LowAttendanceRule().Evaluate(s, Today));
    }

    [Fact]
    public void MissedSubmission_only_counts_past_deadlines()
    {
        var s = Snapshot(assessments:
        [
            new AssessmentOutcome("CE101", "CW1", Today.AddDays(-3), Submitted: false, Mark: null),
            new AssessmentOutcome("CE101", "CW2", Today.AddDays(5), Submitted: false, Mark: null),
            new AssessmentOutcome("CE152", "CW1", Today.AddDays(-10), Submitted: true, Mark: 65)
        ]);
        var flag = Assert.Single(new MissedSubmissionRule().Evaluate(s, Today));
        Assert.Equal(AlertSeverity.Medium, flag.Severity);
        Assert.Contains("CE101 CW1", flag.Reason);
    }

    [Fact]
    public void LowMark_flags_below_pass_mark()
    {
        var s = Snapshot(assessments:
        [
            new AssessmentOutcome("CE101", "CW1", Today.AddDays(-30), true, 38),
            new AssessmentOutcome("CE152", "CW1", Today.AddDays(-30), true, 40)
        ]);
        Assert.Equal(AlertSeverity.Medium, Assert.Single(new LowMarkRule().Evaluate(s, Today)).Severity);
    }

    [Fact]
    public void Engine_returns_highest_severity_first()
    {
        var s = Snapshot(
            [Module("CE101", Enumerable.Repeat(AttendanceStatus.Absent, 8).ToArray())],
            [new AssessmentOutcome("CE101", "CW1", Today.AddDays(-30), true, 30)]);
        var flags = RiskEngine.Default().Evaluate(s, Today);
        Assert.True(flags.Count >= 3);
        Assert.Equal(AlertSeverity.High, flags[0].Severity);
    }
}
