namespace EarlyAlert.Domain.Entities;

public enum AlertSeverity
{
    Low = 0,
    Medium = 1,
    High = 2
}

public enum AlertStatus
{
    Open = 0,
    Acknowledged = 1,
    Resolved = 2
}

public class Alert
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public required string RuleCode { get; set; }
    public AlertSeverity Severity { get; set; }
    public required string Reason { get; set; }
    public DateTime RaisedAtUtc { get; set; }
    public AlertStatus Status { get; set; } = AlertStatus.Open;
    public DateTime? ResolvedAtUtc { get; set; }
}
