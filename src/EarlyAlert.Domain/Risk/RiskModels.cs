using EarlyAlert.Domain.Entities;

namespace EarlyAlert.Domain.Risk;

/// <summary>A read-only snapshot of everything the risk rules need to know about one student.</summary>
public sealed record StudentRiskSnapshot(
    int StudentId,
    IReadOnlyList<ModuleAttendance> Attendance,
    IReadOnlyList<AssessmentOutcome> Assessments);

public sealed record ModuleAttendance(
    string ModuleCode,
    IReadOnlyList<(DateOnly Date, AttendanceStatus Status)> Sessions);

public sealed record AssessmentOutcome(
    string ModuleCode,
    string Title,
    DateOnly DueDate,
    bool Submitted,
    decimal? Mark);

public sealed record RiskFlag(string RuleCode, AlertSeverity Severity, string Reason);
