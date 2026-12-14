using EarlyAlert.Application.Abstractions;
using EarlyAlert.Application.Import;
using EarlyAlert.Application.Students;
using EarlyAlert.Domain.Entities;
using EarlyAlert.Domain.Risk;
using Microsoft.EntityFrameworkCore;

namespace EarlyAlert.Web.Api;

/// <summary>
/// Minimal API for system-to-system integration (e.g. a timetabling or student records system).
/// Callers authenticate with an API key in the X-Api-Key header.
/// </summary>
public static class ApiEndpoints
{
    public static IEndpointRouteBuilder MapIntegrationApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1")
            .AddEndpointFilter<ApiKeyFilter>()
            .WithTags("Integration");

        api.MapPost("/attendance/import", async (ImportAttendanceRequest request, IDispatcher dispatcher, CancellationToken ct) =>
            {
                if (request.Rows is null || request.Rows.Count == 0)
                    return Results.ValidationProblem(new Dictionary<string, string[]> { ["rows"] = ["At least one row is required."] });
                if (request.Rows.Count > ImportAttendanceHandler.MaxRows)
                    return Results.ValidationProblem(new Dictionary<string, string[]> { ["rows"] = [$"At most {ImportAttendanceHandler.MaxRows} rows per request."] });

                var result = await dispatcher.SendAsync(new ImportAttendanceCommand(request.AcademicYear, request.Rows), ct);
                return Results.Ok(result);
            })
            .WithName("ImportAttendance")
            .WithSummary("Insert or update attendance records")
            .WithDescription("Rows are matched on student number, module code and session date. Unmatched rows are returned in `rejected`.");

        api.MapGet("/students/{studentNumber}/alerts", async (string studentNumber, IApplicationDbContext db, CancellationToken ct) =>
            {
                var student = await db.Students.AsNoTracking()
                    .Where(s => s.StudentNumber == studentNumber)
                    .Select(s => new
                    {
                        s.StudentNumber,
                        OpenAlerts = s.Alerts.Where(a => a.Status != AlertStatus.Resolved)
                            .OrderByDescending(a => a.Severity)
                            .Select(a => new AlertDto(a.RuleCode, a.Severity.ToString(), a.Reason, a.RaisedAtUtc))
                            .ToList()
                    })
                    .FirstOrDefaultAsync(ct);

                return student is null ? Results.NotFound() : Results.Ok(student);
            })
            .WithName("GetStudentAlerts")
            .WithSummary("Open alerts for one student");

        return app;
    }

    public sealed record ImportAttendanceRequest(string AcademicYear, List<AttendanceRow> Rows);
    public sealed record AlertDto(string RuleCode, string Severity, string Reason, DateTime RaisedAtUtc);
}

public sealed class ApiKeyFilter(IConfiguration config) : IEndpointFilter
{
    public const string HeaderName = "X-Api-Key";

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var expected = config["Integration:ApiKey"];
        if (string.IsNullOrEmpty(expected))
            return Results.Problem("The integration API is not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

        var supplied = context.HttpContext.Request.Headers[HeaderName].ToString();
        var match = System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(supplied), System.Text.Encoding.UTF8.GetBytes(expected));

        return match ? await next(context) : Results.Unauthorized();
    }
}
