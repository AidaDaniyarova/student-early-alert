namespace EarlyAlert.Application.Abstractions;

/// <summary>Abstracts "now" so commands and tests are deterministic.</summary>
public interface IClock
{
    DateTime UtcNow { get; }
    DateOnly Today => DateOnly.FromDateTime(UtcNow);
}

public sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
