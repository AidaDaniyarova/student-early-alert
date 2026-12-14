namespace EarlyAlert.Domain.Entities;

public class Student
{
    public int Id { get; set; }
    public required string StudentNumber { get; set; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public required string Email { get; set; }
    public required string Programme { get; set; }
    public int YearOfStudy { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>When the student left (graduated or withdrew). Starts the data retention clock.</summary>
    public DateTime? LeftAtUtc { get; set; }

    /// <summary>Set once personal data has been removed under the retention policy.</summary>
    public DateTime? AnonymisedAtUtc { get; set; }

    /// <summary>Identity user id of the personal academic tutor.</summary>
    public string? PersonalTutorId { get; set; }

    public ICollection<Enrolment> Enrolments { get; set; } = new List<Enrolment>();
    public ICollection<Alert> Alerts { get; set; } = new List<Alert>();
    public ICollection<TutorNote> TutorNotes { get; set; } = new List<TutorNote>();

    public string FullName => $"{FirstName} {LastName}";
}
