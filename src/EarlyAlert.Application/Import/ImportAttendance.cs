using EarlyAlert.Application.Abstractions;
using EarlyAlert.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EarlyAlert.Application.Import;

/// <summary>
/// Upserts attendance sent by an external system (e.g. a timetabling or card-swipe system),
/// keyed by student number, module code and session date. Rows that cannot be matched are
/// reported back rather than failing the whole batch.
/// </summary>
public sealed record ImportAttendanceCommand(string AcademicYear, IReadOnlyList<AttendanceRow> Rows) : ICommand<ImportResult>;

public sealed record AttendanceRow(string StudentNumber, string ModuleCode, DateOnly SessionDate, AttendanceStatus Status);

public sealed record ImportResult(int Inserted, int Updated, IReadOnlyList<string> Rejected);

public sealed class ImportAttendanceHandler(IApplicationDbContext db) : ICommandHandler<ImportAttendanceCommand, ImportResult>
{
    public const int MaxRows = 5000;

    public async Task<ImportResult> HandleAsync(ImportAttendanceCommand command, CancellationToken ct)
    {
        if (command.Rows.Count > MaxRows)
            throw new ArgumentException($"A batch can contain at most {MaxRows} rows.", nameof(command));

        var numbers = command.Rows.Select(r => r.StudentNumber).Distinct().ToList();
        var codes = command.Rows.Select(r => r.ModuleCode).Distinct().ToList();

        var enrolments = await db.Enrolments
            .Where(e => numbers.Contains(e.Student.StudentNumber) && codes.Contains(e.Module.Code) && e.Module.AcademicYear == command.AcademicYear)
            .Select(e => new { e.Id, e.Student.StudentNumber, e.Module.Code })
            .ToDictionaryAsync(e => (e.StudentNumber, e.Code), e => e.Id, ct);

        var enrolmentIds = enrolments.Values.ToList();
        var dates = command.Rows.Select(r => r.SessionDate).Distinct().ToList();
        var existing = await db.AttendanceRecords
            .Where(a => enrolmentIds.Contains(a.EnrolmentId) && dates.Contains(a.SessionDate))
            .ToDictionaryAsync(a => (a.EnrolmentId, a.SessionDate), ct);

        int inserted = 0, updated = 0;
        var rejected = new List<string>();

        foreach (var (row, index) in command.Rows.Select((r, i) => (r, i)))
        {
            if (!Enum.IsDefined(row.Status))
            {
                rejected.Add($"Row {index + 1}: unknown status '{row.Status}'.");
                continue;
            }
            if (!enrolments.TryGetValue((row.StudentNumber, row.ModuleCode), out var enrolmentId))
            {
                rejected.Add($"Row {index + 1}: {row.StudentNumber} is not enrolled on {row.ModuleCode} in {command.AcademicYear}.");
                continue;
            }

            if (existing.TryGetValue((enrolmentId, row.SessionDate), out var record))
            {
                if (record.Status != row.Status) { record.Status = row.Status; updated++; }
            }
            else
            {
                record = new AttendanceRecord { EnrolmentId = enrolmentId, SessionDate = row.SessionDate, Status = row.Status };
                db.AttendanceRecords.Add(record);
                existing[(enrolmentId, row.SessionDate)] = record;
                inserted++;
            }
        }

        await db.SaveChangesAsync(ct);
        return new ImportResult(inserted, updated, rejected);
    }
}
