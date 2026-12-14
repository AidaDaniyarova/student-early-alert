using EarlyAlert.Domain.Entities;
using EarlyAlert.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarlyAlert.Infrastructure.Persistence.Configurations;

public class StudentConfiguration : IEntityTypeConfiguration<Student>
{
    public void Configure(EntityTypeBuilder<Student> b)
    {
        b.Property(s => s.StudentNumber).HasMaxLength(20).IsUnicode(false);
        b.HasIndex(s => s.StudentNumber).IsUnique();
        b.Property(s => s.FirstName).HasMaxLength(100);
        b.Property(s => s.LastName).HasMaxLength(100);
        b.Property(s => s.Email).HasMaxLength(256);
        b.Property(s => s.Programme).HasMaxLength(150);
        b.Property(s => s.PersonalTutorId).HasMaxLength(450);
        b.HasIndex(s => new { s.PersonalTutorId, s.IsActive });
        // Matches the student list: WHERE IsActive = 1 ORDER BY LastName, FirstName (keyed paging without a sort).
        b.HasIndex(s => new { s.IsActive, s.LastName, s.FirstName });
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(s => s.PersonalTutorId).OnDelete(DeleteBehavior.SetNull);
        b.Ignore(s => s.FullName);
        b.HasIndex(s => new { s.IsActive, s.LeftAtUtc }).HasFilter("[AnonymisedAtUtc] IS NULL");
        b.ToTable(t => t.HasCheckConstraint("CK_Student_Year", "[YearOfStudy] BETWEEN 0 AND 7"));
    }
}

public class ModuleConfiguration : IEntityTypeConfiguration<Module>
{
    public void Configure(EntityTypeBuilder<Module> b)
    {
        b.Property(m => m.Code).HasMaxLength(20).IsUnicode(false);
        b.Property(m => m.Title).HasMaxLength(200);
        b.Property(m => m.AcademicYear).HasMaxLength(9).IsUnicode(false);
        b.HasIndex(m => new { m.Code, m.AcademicYear }).IsUnique();
    }
}

public class EnrolmentConfiguration : IEntityTypeConfiguration<Enrolment>
{
    public void Configure(EntityTypeBuilder<Enrolment> b)
    {
        b.HasIndex(e => new { e.StudentId, e.ModuleId }).IsUnique();
        b.HasOne(e => e.Student).WithMany(s => s.Enrolments).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(e => e.Module).WithMany(m => m.Enrolments).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AttendanceConfiguration : IEntityTypeConfiguration<AttendanceRecord>
{
    public void Configure(EntityTypeBuilder<AttendanceRecord> b)
    {
        b.HasIndex(a => new { a.EnrolmentId, a.SessionDate }).IsUnique();
        b.Property(a => a.Status).HasConversion<byte>();
    }
}

public class AssessmentConfiguration : IEntityTypeConfiguration<Assessment>
{
    public void Configure(EntityTypeBuilder<Assessment> b)
    {
        b.Property(a => a.Title).HasMaxLength(200);
        b.ToTable(t => t.HasCheckConstraint("CK_Assessment_Weight", "[WeightPercent] BETWEEN 0 AND 100"));
    }
}

public class SubmissionConfiguration : IEntityTypeConfiguration<Submission>
{
    public void Configure(EntityTypeBuilder<Submission> b)
    {
        b.Property(s => s.Mark).HasPrecision(5, 2);
        b.HasIndex(s => new { s.AssessmentId, s.StudentId }).IsUnique();
        b.HasOne(s => s.Student).WithMany().OnDelete(DeleteBehavior.Cascade);
        b.HasOne(s => s.Assessment).WithMany(a => a.Submissions).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("CK_Submission_Mark", "[Mark] IS NULL OR [Mark] BETWEEN 0 AND 100"));
    }
}

public class AlertConfiguration : IEntityTypeConfiguration<Alert>
{
    public void Configure(EntityTypeBuilder<Alert> b)
    {
        b.Property(a => a.RuleCode).HasMaxLength(50).IsUnicode(false);
        b.Property(a => a.Reason).HasMaxLength(1000);
        b.Property(a => a.Severity).HasConversion<byte>();
        b.Property(a => a.Status).HasConversion<byte>();
        b.HasIndex(a => new { a.StudentId, a.Status });
    }
}

public class TutorNoteConfiguration : IEntityTypeConfiguration<TutorNote>
{
    public void Configure(EntityTypeBuilder<TutorNote> b)
    {
        b.Property(n => n.Content).HasMaxLength(4000);
        b.Property(n => n.AuthorId).HasMaxLength(450);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(n => n.AuthorId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(n => new { n.StudentId, n.CreatedAtUtc });
    }
}
