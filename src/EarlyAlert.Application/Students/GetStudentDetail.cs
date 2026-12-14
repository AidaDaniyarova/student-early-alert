using EarlyAlert.Application.Abstractions;
using EarlyAlert.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EarlyAlert.Application.Students;

public sealed record GetStudentDetailQuery(int StudentId) : IQuery<StudentDetail?>;

public sealed record StudentDetail(
    int Id, string StudentNumber, string FullName, string Email, string Programme, int YearOfStudy, string? PersonalTutorId, bool IsActive,
    IReadOnlyList<AlertItem> Alerts,
    IReadOnlyList<ModuleSummary> Modules,
    IReadOnlyList<NoteItem> Notes);

public sealed record AlertItem(int Id, string RuleCode, AlertSeverity Severity, string Reason, AlertStatus Status, DateTime RaisedAtUtc);
public sealed record ModuleSummary(string Code, string Title, int Sessions, int Attended, int Absent, IReadOnlyList<MarkItem> Marks)
{
    public decimal? AttendanceRate => Sessions == 0 ? null : (decimal)Attended / Sessions;
}
public sealed record MarkItem(string Title, DateOnly DueDate, bool Submitted, decimal? Mark);
public sealed record NoteItem(DateTime CreatedAtUtc, DateOnly? MeetingDate, string Content, string AuthorId);

public sealed class GetStudentDetailHandler(IApplicationDbContext db) : IQueryHandler<GetStudentDetailQuery, StudentDetail?>
{
    public async Task<StudentDetail?> HandleAsync(GetStudentDetailQuery query, CancellationToken ct)
    {
        var s = await db.Students.AsNoTracking().FirstOrDefaultAsync(x => x.Id == query.StudentId, ct);
        if (s is null) return null;

        var alerts = await db.Alerts.AsNoTracking()
            .Where(a => a.StudentId == s.Id)
            .OrderBy(a => a.Status).ThenByDescending(a => a.Severity).ThenByDescending(a => a.RaisedAtUtc)
            .Select(a => new AlertItem(a.Id, a.RuleCode, a.Severity, a.Reason, a.Status, a.RaisedAtUtc))
            .ToListAsync(ct);

        var modules = await db.Enrolments.AsNoTracking()
            .Where(e => e.StudentId == s.Id)
            .OrderBy(e => e.Module.Code)
            .Select(e => new
            {
                e.Module.Code, e.Module.Title,
                Sessions = e.Attendance.Count(a => a.Status != AttendanceStatus.AuthorisedAbsence),
                Attended = e.Attendance.Count(a => a.Status == AttendanceStatus.Present || a.Status == AttendanceStatus.Late),
                Absent = e.Attendance.Count(a => a.Status == AttendanceStatus.Absent),
                Marks = e.Module.Assessments.OrderBy(a => a.DueDate)
                    .Select(a => new
                    {
                        a.Title, a.DueDate,
                        Sub = a.Submissions.Where(x => x.StudentId == s.Id).Select(x => new { x.SubmittedAtUtc, x.Mark }).FirstOrDefault()
                    }).ToList()
            })
            .ToListAsync(ct);

        var notes = await db.TutorNotes.AsNoTracking()
            .Where(n => n.StudentId == s.Id)
            .OrderByDescending(n => n.CreatedAtUtc)
            .Select(n => new NoteItem(n.CreatedAtUtc, n.MeetingDate, n.Content, n.AuthorId))
            .ToListAsync(ct);

        return new StudentDetail(
            s.Id, s.StudentNumber, s.FullName, s.Email, s.Programme, s.YearOfStudy, s.PersonalTutorId, s.IsActive,
            alerts,
            modules.Select(m => new ModuleSummary(m.Code, m.Title, m.Sessions, m.Attended, m.Absent,
                m.Marks.Select(x => new MarkItem(x.Title, x.DueDate, x.Sub?.SubmittedAtUtc != null, x.Sub?.Mark)).ToList())).ToList(),
            notes);
    }
}
