using EarlyAlert.Application.Abstractions;
using EarlyAlert.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EarlyAlert.Application.DataProtection;

/// <summary>Marks a student as having left. Open alerts are closed because nobody will act on them.</summary>
public sealed record RecordStudentLeftCommand(int StudentId) : ICommand<bool>;

public sealed class RecordStudentLeftHandler(IApplicationDbContext db, IClock clock) : ICommandHandler<RecordStudentLeftCommand, bool>
{
    public async Task<bool> HandleAsync(RecordStudentLeftCommand command, CancellationToken ct)
    {
        var student = await db.Students.Include(s => s.Alerts).FirstOrDefaultAsync(s => s.Id == command.StudentId, ct)
            ?? throw new NotFoundException(nameof(Student), command.StudentId);
        if (!student.IsActive) return false;

        student.IsActive = false;
        student.LeftAtUtc = clock.UtcNow;
        foreach (var alert in student.Alerts.Where(a => a.Status != AlertStatus.Resolved))
        {
            alert.Status = AlertStatus.Resolved;
            alert.ResolvedAtUtc = clock.UtcNow;
        }
        await db.SaveChangesAsync(ct);
        return true;
    }
}

/// <summary>
/// Applies the retention policy (UK GDPR storage limitation): once a student has been gone for the retention
/// period, remove what identifies them. Tutor notes are deleted because free text can hold anything, including
/// special category data such as health. Attendance and marks are kept, detached from identity, so cohort
/// statistics stay correct.
/// </summary>
public sealed record ApplyRetentionPolicyCommand(int RetentionYears) : ICommand<int>;

public sealed class ApplyRetentionPolicyHandler(IApplicationDbContext db, IClock clock) : ICommandHandler<ApplyRetentionPolicyCommand, int>
{
    public async Task<int> HandleAsync(ApplyRetentionPolicyCommand command, CancellationToken ct)
    {
        if (command.RetentionYears < 1)
            throw new ArgumentOutOfRangeException(nameof(command), "Retention must be at least one year.");

        var cutoff = clock.UtcNow.AddYears(-command.RetentionYears);
        var due = await db.Students
            .Where(s => !s.IsActive && s.AnonymisedAtUtc == null && s.LeftAtUtc != null && s.LeftAtUtc < cutoff)
            .Include(s => s.TutorNotes)
            .Include(s => s.Alerts)
            .ToListAsync(ct);

        foreach (var s in due)
        {
            s.StudentNumber = $"ANON-{s.Id}";
            s.FirstName = "Former";
            s.LastName = "student";
            s.Email = $"anon-{s.Id}@invalid";
            s.PersonalTutorId = null;
            s.AnonymisedAtUtc = clock.UtcNow;
            db.TutorNotes.RemoveRange(s.TutorNotes);
            foreach (var alert in s.Alerts) alert.Reason = "Removed under the retention policy.";
        }

        await db.SaveChangesAsync(ct);
        return due.Count;
    }
}
