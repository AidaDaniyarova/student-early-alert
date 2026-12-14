using EarlyAlert.Application.Abstractions;
using EarlyAlert.Application.Students;
using EarlyAlert.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace EarlyAlert.Web.Controllers;

[Authorize(Roles = $"{Roles.Admin},{Roles.Tutor},{Roles.StudentSupport}")]
public class StudentsController(IDispatcher dispatcher, UserManager<ApplicationUser> users) : Controller
{
    public async Task<IActionResult> Index(string? search, bool mine = false, int page = 1, CancellationToken ct = default)
    {
        // Tutors see their own tutees by default; support staff and admins see the whole cohort.
        var onlyMine = mine || (User.IsInRole(Roles.Tutor) && !User.IsInRole(Roles.Admin) && !User.IsInRole(Roles.StudentSupport));
        var tutorId = onlyMine ? users.GetUserId(User) : null;

        var result = await dispatcher.QueryAsync(new GetStudentsQuery(search, tutorId, page), ct);
        ViewData["Search"] = search;
        ViewData["Mine"] = onlyMine;
        return View(result);
    }
}
