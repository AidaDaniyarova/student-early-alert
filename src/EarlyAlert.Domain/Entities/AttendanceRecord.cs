namespace EarlyAlert.Domain.Entities;

public enum AttendanceStatus
{
    Present = 0,
    Late = 1,
    Absent = 2,
    AuthorisedAbsence = 3
}

public class AttendanceRecord
{
    public long Id { get; set; }
    public int EnrolmentId { get; set; }
    public Enrolment Enrolment { get; set; } = null!;
    public DateOnly SessionDate { get; set; }
    public AttendanceStatus Status { get; set; }
}
