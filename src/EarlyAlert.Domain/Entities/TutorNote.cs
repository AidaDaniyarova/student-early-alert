namespace EarlyAlert.Domain.Entities;

public class TutorNote
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public required string AuthorId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateOnly? MeetingDate { get; set; }
    public required string Content { get; set; }
}
