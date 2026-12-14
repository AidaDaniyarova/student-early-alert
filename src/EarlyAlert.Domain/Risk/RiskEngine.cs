namespace EarlyAlert.Domain.Risk;

public sealed class RiskEngine(IEnumerable<IRiskRule> rules)
{
    public static RiskEngine Default() => new(
    [
        new ConsecutiveAbsenceRule(),
        new LowAttendanceRule(),
        new MissedSubmissionRule(),
        new LowMarkRule()
    ]);

    public IReadOnlyList<RiskFlag> Evaluate(StudentRiskSnapshot snapshot, DateOnly today) =>
        rules.SelectMany(r => r.Evaluate(snapshot, today))
             .OrderByDescending(f => f.Severity)
             .ToList();
}
