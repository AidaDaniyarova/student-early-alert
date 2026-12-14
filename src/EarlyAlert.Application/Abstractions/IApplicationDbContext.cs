using EarlyAlert.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EarlyAlert.Application.Abstractions;

public interface IApplicationDbContext
{
    DbSet<Student> Students { get; }
    DbSet<Module> Modules { get; }
    DbSet<Enrolment> Enrolments { get; }
    DbSet<AttendanceRecord> AttendanceRecords { get; }
    DbSet<Assessment> Assessments { get; }
    DbSet<Submission> Submissions { get; }
    DbSet<Alert> Alerts { get; }
    DbSet<TutorNote> TutorNotes { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
