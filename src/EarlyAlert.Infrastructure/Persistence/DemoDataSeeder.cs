using EarlyAlert.Domain.Entities;
using EarlyAlert.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace EarlyAlert.Infrastructure.Persistence;

/// <summary>
/// Seeds roles, demo staff accounts and a fictional cohort. All people and data are synthetic.
/// A fixed random seed keeps the demo identical on every run.
/// </summary>
public class DemoDataSeeder(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    RoleManager<IdentityRole> roles,
    IConfiguration config,
    ILogger<DemoDataSeeder> logger)
{
    public const string DemoPassword = "Demo!2026";

    private static readonly string[] FirstNames =
        ["Amelia", "Oliver", "Isla", "George", "Ava", "Noah", "Mia", "Arthur", "Freya", "Leo",
         "Zara", "Yusuf", "Priya", "Kofi", "Mei", "Aida", "Tomasz", "Chloe", "Ibrahim", "Sofia"];

    private static readonly string[] LastNames =
        ["Smith", "Jones", "Patel", "Khan", "Williams", "Brown", "Taylor", "Wilson", "Nowak", "Okafor",
         "Chen", "Evans", "Hughes", "Ali", "Walker", "Roberts", "Green", "Hall", "Murphy", "Ahmed"];

    public async Task SeedAsync(CancellationToken ct = default)
    {
        foreach (var role in Roles.All)
            if (!await roles.RoleExistsAsync(role))
                await roles.CreateAsync(new IdentityRole(role));

        var admin = await EnsureUserAsync("admin@demo.local", "Demo Admin", Roles.Admin);
        var support = await EnsureUserAsync("support@demo.local", "Student Support Team", Roles.StudentSupport);
        var tutors = new[]
        {
            await EnsureUserAsync("tutor1@demo.local", "Dr Helen Carter", Roles.Tutor),
            await EnsureUserAsync("tutor2@demo.local", "Dr Samuel Reid", Roles.Tutor),
            await EnsureUserAsync("tutor3@demo.local", "Prof Anika Shah", Roles.Tutor)
        };

        if (await db.Students.AnyAsync(ct))
            return;

        logger.LogInformation("Seeding demo cohort");
        var rng = new Random(2026);
        const string year = "2026-27";
        var termStart = new DateOnly(2026, 10, 5);

        var modules = new List<Module>
        {
            new() { Code = "CE101", Title = "Programming Fundamentals", Credits = 30, AcademicYear = year },
            new() { Code = "CE152", Title = "Databases and Data Modelling", Credits = 15, AcademicYear = year },
            new() { Code = "CE154", Title = "Web Development", Credits = 15, AcademicYear = year },
            new() { Code = "CE161", Title = "Mathematics for Computing", Credits = 15, AcademicYear = year },
            new() { Code = "CE201", Title = "Software Engineering", Credits = 30, AcademicYear = year },
            new() { Code = "CE231", Title = "Algorithms and Data Structures", Credits = 15, AcademicYear = year }
        };
        foreach (var m in modules)
        {
            m.Assessments.Add(new Assessment { Title = "Coursework 1", DueDate = termStart.AddDays(28), WeightPercent = 30 });
            m.Assessments.Add(new Assessment { Title = "Coursework 2", DueDate = termStart.AddDays(56), WeightPercent = 30 });
            m.Assessments.Add(new Assessment { Title = "Exam", DueDate = new DateOnly(2027, 5, 20), WeightPercent = 40 });
        }
        db.Modules.AddRange(modules);

        var programmes = new[] { "BSc Computer Science", "BSc Software Engineering", "BSc Data Science" };
        var students = new List<Student>();
        // 90 by default; set DemoData:Students higher (e.g. 5000) for load and performance testing.
        var cohortSize = config.GetValue("DemoData:Students", 90);
        for (var i = 0; i < cohortSize; i++)
        {
            var first = FirstNames[rng.Next(FirstNames.Length)];
            var last = LastNames[rng.Next(LastNames.Length)];
            var number = $"26{i + 1:D5}";
            var yearOfStudy = i % 2 == 0 ? 1 : 2;
            var student = new Student
            {
                StudentNumber = number,
                FirstName = first,
                LastName = last,
                Email = $"{first.ToLowerInvariant()}.{last.ToLowerInvariant()}.{number}@student.demo.local",
                Programme = programmes[rng.Next(programmes.Length)],
                YearOfStudy = yearOfStudy,
                PersonalTutorId = tutors[i % tutors.Length].Id
            };

            // Each student gets an engagement profile so the cohort has a realistic spread of risk.
            var engagement = rng.NextDouble() switch { < 0.70 => 0.92, < 0.88 => 0.72, _ => 0.45 };
            var studentModules = modules.Where(m => (yearOfStudy == 1) == m.Code.StartsWith("CE1")).ToList();

            foreach (var module in studentModules)
            {
                var enrolment = new Enrolment { Module = module };
                for (var week = 0; week < 10; week++)
                {
                    var roll = rng.NextDouble();
                    var status = roll < engagement ? (rng.NextDouble() < 0.1 ? AttendanceStatus.Late : AttendanceStatus.Present)
                        : roll < engagement + 0.03 ? AttendanceStatus.AuthorisedAbsence
                        : AttendanceStatus.Absent;
                    enrolment.Attendance.Add(new AttendanceRecord { SessionDate = termStart.AddDays(week * 7), Status = status });
                }
                student.Enrolments.Add(enrolment);

                foreach (var assessment in module.Assessments.Where(a => a.DueDate < new DateOnly(2027, 1, 1)))
                {
                    var submitted = rng.NextDouble() < engagement + 0.05;
                    var mark = submitted ? (decimal)Math.Clamp(Math.Round(35 + engagement * 35 + (rng.NextDouble() - 0.5) * 30), 0, 100) : (decimal?)null;
                    db.Submissions.Add(new Submission
                    {
                        Assessment = assessment,
                        Student = student,
                        SubmittedAtUtc = submitted ? assessment.DueDate.ToDateTime(new TimeOnly(15, 0)).AddDays(-rng.Next(0, 3)) : null,
                        Mark = mark
                    });
                }
            }
            students.Add(student);
        }
        db.Students.AddRange(students);
        db.ChangeTracker.AutoDetectChangesEnabled = false; // large cohorts: avoid O(n^2) change detection
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.AutoDetectChangesEnabled = true;
        logger.LogInformation("Seeded {Students} students and {Modules} modules", students.Count, modules.Count);
    }

    private async Task<ApplicationUser> EnsureUserAsync(string email, string displayName, string role)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = displayName };
            var result = await users.CreateAsync(user, DemoPassword);
            if (!result.Succeeded)
                throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
        }
        if (!await users.IsInRoleAsync(user, role))
            await users.AddToRoleAsync(user, role);
        return user;
    }
}
