using EarlyAlert.Application.Alerts;
using EarlyAlert.Domain.Entities;
using EarlyAlert.Domain.Risk;
using Microsoft.EntityFrameworkCore;

namespace EarlyAlert.Tests;

public class RunRiskAssessmentTests : SqliteTestBase
{
    private static readonly AttendanceStatus[] Good = Enumerable.Repeat(AttendanceStatus.Present, 8).ToArray();
    private static readonly AttendanceStatus[] Poor =
        [AttendanceStatus.Present, AttendanceStatus.Present, AttendanceStatus.Absent, AttendanceStatus.Absent,
         AttendanceStatus.Absent, AttendanceStatus.Present, AttendanceStatus.Absent, AttendanceStatus.Absent];

    private Task<RiskAssessmentSummary> Run() =>
        new RunRiskAssessmentHandler(Db, RiskEngine.Default(), Clock).HandleAsync(new RunRiskAssessmentCommand(), CancellationToken.None);

    [Fact]
    public async Task Raises_alerts_only_for_students_who_match_rules()
    {
        AddStudent("2600001", attendance: Good);
        var (poor, _) = AddStudent("2600002", attendance: Poor);

        var summary = await Run();

        Assert.Equal(2, summary.StudentsEvaluated);
        var alerts = await Db.Alerts.AsNoTracking().ToListAsync();
        Assert.All(alerts, a => Assert.Equal(poor.Id, a.StudentId));
        Assert.Contains(alerts, a => a.RuleCode == "CONSECUTIVE_ABSENCE");
        Assert.Contains(alerts, a => a.RuleCode == "LOW_ATTENDANCE");
        Assert.Equal(alerts.Count, summary.Raised);
    }

    [Fact]
    public async Task Running_twice_does_not_duplicate_alerts()
    {
        AddStudent("2600002", attendance: Poor);
        var first = await Run();
        var second = await Run();

        Assert.Equal(0, second.Raised);
        Assert.Equal(first.Raised, await Db.Alerts.CountAsync());
    }

    [Fact]
    public async Task Auto_resolves_alerts_that_no_longer_apply()
    {
        var (student, _) = AddStudent("2600002", attendance: Poor);
        await Run();

        // The absences were later authorised (e.g. documented illness).
        foreach (var record in Db.AttendanceRecords.Where(a => a.Status == AttendanceStatus.Absent))
            record.Status = AttendanceStatus.AuthorisedAbsence;
        await Db.SaveChangesAsync();

        Clock.UtcNow = Clock.UtcNow.AddHours(1);
        var summary = await Run();

        Assert.True(summary.AutoResolved > 0);
        Assert.False(await Db.Alerts.AnyAsync(a => a.StudentId == student.Id && a.Status != AlertStatus.Resolved));
    }

    [Fact]
    public async Task Merges_the_same_rule_firing_in_several_modules_into_one_alert()
    {
        var (student, _) = AddStudent("2600003", "CE101", Poor);
        var module2 = new Module { Code = "CE152", Title = "CE152", Credits = 15, AcademicYear = "2026-27" };
        var enrolment = new Enrolment { StudentId = student.Id, Module = module2 };
        for (var i = 0; i < Poor.Length; i++)
            enrolment.Attendance.Add(new AttendanceRecord { SessionDate = Clock.Today.AddDays(-7 * (Poor.Length - i)), Status = Poor[i] });
        Db.Enrolments.Add(enrolment);
        await Db.SaveChangesAsync();

        await Run();

        var alert = await Db.Alerts.SingleAsync(a => a.RuleCode == "CONSECUTIVE_ABSENCE");
        Assert.Contains("CE101", alert.Reason);
        Assert.Contains("CE152", alert.Reason);
    }
}
