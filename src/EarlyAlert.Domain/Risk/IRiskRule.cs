namespace EarlyAlert.Domain.Risk;

public interface IRiskRule
{
    string Code { get; }
    IEnumerable<RiskFlag> Evaluate(StudentRiskSnapshot snapshot, DateOnly today);
}
