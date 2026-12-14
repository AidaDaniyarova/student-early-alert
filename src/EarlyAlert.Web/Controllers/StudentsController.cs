using EarlyAlert.Application.Abstractions;
using EarlyAlert.Application.Alerts;
using EarlyAlert.Application.DataProtection;
using EarlyAlert.Application.Notes;
using EarlyAlert.Application.Students;
using EarlyAlert.Domain.Entities;
using EarlyAlert.Infrastructure.Identity;
using EarlyAlert.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EarlyAlert.Web.Controllers;

[Authorize(Roles = $"{Roles.Admin},{Roles.Tutor},{Roles.StudentSupport}")]
public class StudentsController(IDispatcher dispatcher, UserManager<ApplicationUser> users) : Controller
{
    private bool IsTutorOnly => User.IsInRole(Roles.Tutor) && !User.IsInRole(Roles.Admin) && !User.IsInRole(Roles.StudentSupport);

    public async Task<IActionResult> Index(string? search, bool mine = false, int page = 1, CancellationToken ct = default)
    {
        // Tutors see their own tutees; support staff and admins see the whole cohort.
        var onlyMine = mine || IsTutorOnly;
        var tutorId = onlyMine ? users.GetUserId(User) : null;

        var result = await dispatcher.QueryAsync(new GetStudentsQuery(search, tutorId, page), ct);
        ViewData["Search"] = search;
        ViewData["Mine"] = onlyMine;
        return View(result);
    }

    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var student = await dispatcher.QueryAsync(new GetStudentDetailQuery(id), ct);
        if (student is null) return NotFound();
        if (IsTutorOnly && student.PersonalTutorId != users.GetUserId(User)) return Forbid();

        var authorIds = student.Notes.Select(n => n.AuthorId).Distinct().ToList();
        var authors = await users.Users.Where(u => authorIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);

        return View(new StudentDetailsViewModel(student, authors, new AddNoteForm()));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddNote(int id, [Bind(Prefix = "NewNote")] AddNoteForm form, CancellationToken ct)
    {
        if (!await CanAccessAsync(id, ct)) return Forbid();
        if (form.MeetingDate is { } d && d > DateOnly.FromDateTime(DateTime.UtcNow))
            ModelState.AddModelError("NewNote.MeetingDate", "A meeting date cannot be in the future.");

        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            return RedirectToAction(nameof(Details), new { id });
        }

        await dispatcher.SendAsync(new AddTutorNoteCommand(id, users.GetUserId(User)!, form.Content!, form.MeetingDate), ct);
        TempData["Message"] = "Note saved.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeAlertStatus(int id, int alertId, AlertStatus status, CancellationToken ct)
    {
        var restrictTo = IsTutorOnly ? users.GetUserId(User) : null;
        try
        {
            await dispatcher.SendAsync(new ChangeAlertStatusCommand(alertId, status, restrictTo), ct);
        }
        catch (NotFoundException)
        {
            return NotFound();
        }
        TempData["Message"] = $"Alert marked as {status.ToString().ToLowerInvariant()}.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = $"{Roles.Admin},{Roles.StudentSupport}")]
    public async Task<IActionResult> RecordLeft(int id, CancellationToken ct)
    {
        await dispatcher.SendAsync(new RecordStudentLeftCommand(id), ct);
        TempData["Message"] = "Recorded as left. Open alerts were closed; personal data will be anonymised after the retention period.";
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<bool> CanAccessAsync(int studentId, CancellationToken ct)
    {
        if (!IsTutorOnly) return true;
        var student = await dispatcher.QueryAsync(new GetStudentDetailQuery(studentId), ct);
        return student?.PersonalTutorId == users.GetUserId(User);
    }
}
