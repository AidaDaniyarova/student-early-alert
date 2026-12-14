namespace EarlyAlert.Domain.Entities;

public class Enrolment
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public int ModuleId { get; set; }
    public Module Module { get; set; } = null!;

    public ICollection<AttendanceRecord> Attendance { get; set; } = new List<AttendanceRecord>();
}
