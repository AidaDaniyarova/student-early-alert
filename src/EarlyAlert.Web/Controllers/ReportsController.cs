using EarlyAlert.Application.Reports;
using EarlyAlert.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EarlyAlert.Web.Controllers;

[Authorize(Roles = $"{Roles.Admin},{Roles.StudentSupport}")]
public class ReportsController(IReportingService reports) : Controller
{
    public async Task<IActionResult> Index(string academicYear = "2026-27", CancellationToken ct = default)
    {
        ViewData["AcademicYear"] = academicYear;
        var modules = await reports.GetModuleAttendanceAsync(academicYear, ct);
        var programmes = await reports.GetProgrammeRiskAsync(ct);
        return View((modules, programmes));
    }
}
