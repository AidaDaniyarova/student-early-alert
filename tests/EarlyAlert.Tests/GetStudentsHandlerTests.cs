using EarlyAlert.Application.Students;
using EarlyAlert.Domain.Entities;
using EarlyAlert.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EarlyAlert.Tests;

public sealed class GetStudentsHandlerTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly AppDbContext _db;

    public GetStudentsHandlerTests()
    {
        _connection.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();

        _db.Students.AddRange(
            NewStudent("2600001", "Amelia", "Smith"),
            NewStudent("2600002", "Kofi", "Okafor", alerts: [AlertSeverity.Medium, AlertSeverity.High]),
            NewStudent("2600003", "Mei", "Chen", active: false));
        _db.SaveChanges();
    }

    private static Student NewStudent(string number, string first, string last, AlertSeverity[]? alerts = null, bool active = true)
    {
        var s = new Student
        {
            StudentNumber = number, FirstName = first, LastName = last, Email = $"{number}@demo.local",
            Programme = "BSc Computer Science", YearOfStudy = 1, IsActive = active
        };
        foreach (var severity in alerts ?? [])
            s.Alerts.Add(new Alert { RuleCode = "TEST", Reason = "test", Severity = severity, RaisedAtUtc = DateTime.UtcNow });
        return s;
    }

    [Fact]
    public async Task Returns_only_active_students_sorted_by_surname()
    {
        var result = await new GetStudentsHandler(_db).HandleAsync(new GetStudentsQuery(null, null), CancellationToken.None);
        Assert.Equal(2, result.TotalCount);
        Assert.Equal(["Kofi Okafor", "Amelia Smith"], result.Items.Select(i => i.FullName));
    }

    [Fact]
    public async Task Reports_open_alert_count_and_highest_severity()
    {
        var result = await new GetStudentsHandler(_db).HandleAsync(new GetStudentsQuery("Okafor", null), CancellationToken.None);
        var item = Assert.Single(result.Items);
        Assert.Equal(2, item.OpenAlerts);
        Assert.Equal(AlertSeverity.High, item.HighestOpenSeverity);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }
}
