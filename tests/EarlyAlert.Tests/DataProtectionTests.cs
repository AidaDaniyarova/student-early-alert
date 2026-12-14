using EarlyAlert.Application.DataProtection;
using EarlyAlert.Domain.Entities;
using EarlyAlert.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;

namespace EarlyAlert.Tests;

public class DataProtectionTests : SqliteTestBase
{
    private (Student Student, string TutorId) StudentWithNoteAndAlert(string number)
    {
        if (!Db.Users.Any(u => u.Id == "tutor-a"))
            Db.Users.Add(new ApplicationUser { Id = "tutor-a", UserName = "tutor-a" });
        var (student, _) = AddStudent(number, attendance: [AttendanceStatus.Absent, AttendanceStatus.Present], tutorId: "tutor-a");
        Db.TutorNotes.Add(new TutorNote { StudentId = student.Id, AuthorId = "tutor-a", Content = "Discussed a health issue.", CreatedAtUtc = Clock.UtcNow });
        Db.Alerts.Add(new Alert { StudentId = student.Id, RuleCode = "LOW_MARK", Reason = "CE101 CW1 (30)", RaisedAtUtc = Clock.UtcNow });
        Db.SaveChanges();
        return (student, "tutor-a");
    }

    [Fact]
    public async Task Recording_a_student_as_left_closes_open_alerts()
    {
        var (student, _) = StudentWithNoteAndAlert("2600001");
        await new RecordStudentLeftHandler(Db, Clock).HandleAsync(new RecordStudentLeftCommand(student.Id), default);

        var saved = await Db.Students.Include(s => s.Alerts).AsNoTracking().SingleAsync();
        Assert.False(saved.IsActive);
        Assert.Equal(Clock.UtcNow, saved.LeftAtUtc);
        Assert.All(saved.Alerts, a => Assert.Equal(AlertStatus.Resolved, a.Status));
    }

    [Fact]
    public async Task Retention_anonymises_only_students_gone_longer_than_the_period()
    {
        var (old, _) = StudentWithNoteAndAlert("2600001");
        var (recent, _) = StudentWithNoteAndAlert("2600002");
        var (current, _) = StudentWithNoteAndAlert("2600003");

        var handler = new RecordStudentLeftHandler(Db, Clock);
        await handler.HandleAsync(new RecordStudentLeftCommand(old.Id), default);
        Clock.UtcNow = Clock.UtcNow.AddYears(5);
        await handler.HandleAsync(new RecordStudentLeftCommand(recent.Id), default);
        Clock.UtcNow = Clock.UtcNow.AddYears(2); // old left 7 years ago, recent 2 years ago

        var count = await new ApplyRetentionPolicyHandler(Db, Clock).HandleAsync(new ApplyRetentionPolicyCommand(6), default);

        Assert.Equal(1, count);
        var anonymised = await Db.Students.AsNoTracking().SingleAsync(s => s.Id == old.Id);
        Assert.Equal($"ANON-{old.Id}", anonymised.StudentNumber);
        Assert.DoesNotContain("2600001", anonymised.Email);
        Assert.Null(anonymised.PersonalTutorId);
        Assert.False(await Db.TutorNotes.AnyAsync(n => n.StudentId == old.Id));
        Assert.True(await Db.AttendanceRecords.AnyAsync(a => a.Enrolment.StudentId == old.Id)); // statistics kept

        Assert.True(await Db.TutorNotes.AnyAsync(n => n.StudentId == recent.Id));
        Assert.True(await Db.TutorNotes.AnyAsync(n => n.StudentId == current.Id));

        // Running again changes nothing.
        Assert.Equal(0, await new ApplyRetentionPolicyHandler(Db, Clock).HandleAsync(new ApplyRetentionPolicyCommand(6), default));
    }
}
