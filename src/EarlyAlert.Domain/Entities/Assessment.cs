namespace EarlyAlert.Domain.Entities;

public class Assessment
{
    public int Id { get; set; }
    public int ModuleId { get; set; }
    public Module Module { get; set; } = null!;
    public required string Title { get; set; }
    public DateOnly DueDate { get; set; }

    /// <summary>Weighting of the assessment within the module, 0-100.</summary>
    public int WeightPercent { get; set; }

    public ICollection<Submission> Submissions { get; set; } = new List<Submission>();
}

public class Submission
{
    public int Id { get; set; }
    public int AssessmentId { get; set; }
    public Assessment Assessment { get; set; } = null!;
    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public DateTime? SubmittedAtUtc { get; set; }

    /// <summary>Mark out of 100, null until marked.</summary>
    public decimal? Mark { get; set; }
}
