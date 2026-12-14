namespace EarlyAlert.Domain.Entities;

public class Module
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Title { get; set; }
    public int Credits { get; set; }
    public required string AcademicYear { get; set; }

    public ICollection<Enrolment> Enrolments { get; set; } = new List<Enrolment>();
    public ICollection<Assessment> Assessments { get; set; } = new List<Assessment>();
}
