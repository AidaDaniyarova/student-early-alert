using EarlyAlert.Application.Abstractions;
using EarlyAlert.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EarlyAlert.Application.Students;

public sealed record GetStudentsQuery(string? Search, string? TutorId, int Page = 1, int PageSize = 25)
    : IQuery<PagedResult<StudentListItem>>;

public sealed record StudentListItem(
    int Id, string StudentNumber, string FullName, string Programme, int YearOfStudy,
    int OpenAlerts, AlertSeverity? HighestOpenSeverity);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public sealed class GetStudentsHandler(IApplicationDbContext db)
    : IQueryHandler<GetStudentsQuery, PagedResult<StudentListItem>>
{
    public async Task<PagedResult<StudentListItem>> HandleAsync(GetStudentsQuery query, CancellationToken ct)
    {
        var students = db.Students.AsNoTracking().Where(s => s.IsActive);

        if (!string.IsNullOrWhiteSpace(query.TutorId))
            students = students.Where(s => s.PersonalTutorId == query.TutorId);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            students = students.Where(s =>
                s.StudentNumber.Contains(term) || s.FirstName.Contains(term) || s.LastName.Contains(term));
        }

        var total = await students.CountAsync(ct);
        var page = Math.Max(1, query.Page);

        var items = await students
            .OrderBy(s => s.LastName).ThenBy(s => s.FirstName)
            .Skip((page - 1) * query.PageSize).Take(query.PageSize)
            .Select(s => new StudentListItem(
                s.Id, s.StudentNumber, s.FirstName + " " + s.LastName, s.Programme, s.YearOfStudy,
                s.Alerts.Count(a => a.Status != AlertStatus.Resolved),
                s.Alerts.Where(a => a.Status != AlertStatus.Resolved)
                        .Max(a => (AlertSeverity?)a.Severity)))
            .ToListAsync(ct);

        return new PagedResult<StudentListItem>(items, page, query.PageSize, total);
    }
}
