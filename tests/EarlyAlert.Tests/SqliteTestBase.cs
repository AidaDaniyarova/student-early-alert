using EarlyAlert.Application.Abstractions;
using EarlyAlert.Domain.Entities;
using EarlyAlert.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EarlyAlert.Tests;

public abstract class SqliteTestBase : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    protected AppDbContext Db { get; }
    protected FixedClock Clock { get; } = new(new DateTime(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc));

    protected SqliteTestBase()
    {
        _connection.Open();
        Db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        Db.Database.EnsureCreated();
    }

    /// <summary>Adds a module and an enrolled student with the given attendance pattern (one session per week, ending last week).</summary>
    protected (Student Student, Module Module) AddStudent(string number, string moduleCode = "CE101", AttendanceStatus[]? attendance = null, string? tutorId = null)
    {
        var module = Db.Modules.Local.FirstOrDefault(m => m.Code == moduleCode)
                     ?? Db.Modules.Add(new Module { Code = moduleCode, Title = moduleCode, Credits = 15, AcademicYear = "2026-27" }).Entity;
        var student = new Student
        {
            StudentNumber = number, FirstName = "Test", LastName = number, Email = $"{number}@demo.local",
            Programme = "BSc Computer Science", YearOfStudy = 1, PersonalTutorId = tutorId
        };
        var enrolment = new Enrolment { Module = module };
        var statuses = attendance ?? [];
        for (var i = 0; i < statuses.Length; i++)
            enrolment.Attendance.Add(new AttendanceRecord { SessionDate = Clock.Today.AddDays(-7 * (statuses.Length - i)), Status = statuses[i] });
        student.Enrolments.Add(enrolment);
        Db.Students.Add(student);
        Db.SaveChanges();
        return (student, module);
    }

    public void Dispose()
    {
        Db.Dispose();
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }
}

public sealed class FixedClock(DateTime utcNow) : IClock
{
    public DateTime UtcNow { get; set; } = utcNow;
    public DateOnly Today => DateOnly.FromDateTime(UtcNow);
}
