using EarlyAlert.Application.Abstractions;
using EarlyAlert.Application.Alerts;
using EarlyAlert.Application.Import;
using EarlyAlert.Application.Notes;
using EarlyAlert.Domain.Entities;
using EarlyAlert.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;

namespace EarlyAlert.Tests;

public class CommandTests : SqliteTestBase
{
    private string AddTutor(string id)
    {
        Db.Users.Add(new ApplicationUser { Id = id, UserName = id, DisplayName = id });
        Db.SaveChanges();
        return id;
    }

    [Fact]
    public async Task AddTutorNote_saves_trimmed_note()
    {
        var tutor = AddTutor("tutor-a");
        var (student, _) = AddStudent("2600001", tutorId: tutor);

        await new AddTutorNoteHandler(Db, Clock).HandleAsync(
            new AddTutorNoteCommand(student.Id, tutor, "  Met to discuss workload.  ", Clock.Today), CancellationToken.None);

        var note = await Db.TutorNotes.SingleAsync();
        Assert.Equal("Met to discuss workload.", note.Content);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AddTutorNote_rejects_empty_content(string content)
    {
        var tutor = AddTutor("tutor-a");
        var (student, _) = AddStudent("2600001", tutorId: tutor);
        await Assert.ThrowsAsync<ArgumentException>(() => new AddTutorNoteHandler(Db, Clock)
            .HandleAsync(new AddTutorNoteCommand(student.Id, tutor, content, null), CancellationToken.None));
    }

    [Fact]
    public async Task AddTutorNote_rejects_future_meeting_date()
    {
        var tutor = AddTutor("tutor-a");
        var (student, _) = AddStudent("2600001", tutorId: tutor);
        await Assert.ThrowsAsync<ArgumentException>(() => new AddTutorNoteHandler(Db, Clock)
            .HandleAsync(new AddTutorNoteCommand(student.Id, tutor, "x", Clock.Today.AddDays(1)), CancellationToken.None));
    }

    [Fact]
    public async Task ChangeAlertStatus_blocks_tutor_from_another_tutors_student()
    {
        var mine = AddTutor("tutor-a");
        var other = AddTutor("tutor-b");
        var (student, _) = AddStudent("2600001", tutorId: other);
        var alert = new Alert { StudentId = student.Id, RuleCode = "LOW_MARK", Reason = "x", RaisedAtUtc = Clock.UtcNow };
        Db.Alerts.Add(alert);
        await Db.SaveChangesAsync();

        var handler = new ChangeAlertStatusHandler(Db, Clock);
        await Assert.ThrowsAsync<NotFoundException>(() =>
            handler.HandleAsync(new ChangeAlertStatusCommand(alert.Id, AlertStatus.Resolved, mine), CancellationToken.None));

        await handler.HandleAsync(new ChangeAlertStatusCommand(alert.Id, AlertStatus.Resolved, other), CancellationToken.None);
        Assert.Equal(AlertStatus.Resolved, (await Db.Alerts.AsNoTracking().SingleAsync()).Status);
    }

    [Fact]
    public async Task ImportAttendance_inserts_updates_and_rejects_rows()
    {
        AddStudent("2600001", attendance: [AttendanceStatus.Absent]);
        var existingDate = Clock.Today.AddDays(-7);

        var result = await new ImportAttendanceHandler(Db).HandleAsync(new ImportAttendanceCommand("2026-27",
        [
            new AttendanceRow("2600001", "CE101", existingDate, AttendanceStatus.AuthorisedAbsence), // update
            new AttendanceRow("2600001", "CE101", Clock.Today, AttendanceStatus.Present),             // insert
            new AttendanceRow("2600001", "CE999", Clock.Today, AttendanceStatus.Present),             // not enrolled
            new AttendanceRow("9999999", "CE101", Clock.Today, AttendanceStatus.Present)              // unknown student
        ]), CancellationToken.None);

        Assert.Equal(1, result.Inserted);
        Assert.Equal(1, result.Updated);
        Assert.Equal(2, result.Rejected.Count);
        Assert.Equal(2, await Db.AttendanceRecords.CountAsync());
    }
}
