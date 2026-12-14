using EarlyAlert.Application.Abstractions;
using EarlyAlert.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EarlyAlert.Application.Notes;

public sealed record AddTutorNoteCommand(int StudentId, string AuthorId, string Content, DateOnly? MeetingDate) : ICommand<int>;

public sealed class AddTutorNoteHandler(IApplicationDbContext db, IClock clock) : ICommandHandler<AddTutorNoteCommand, int>
{
    public const int MaxLength = 4000;

    public async Task<int> HandleAsync(AddTutorNoteCommand command, CancellationToken ct)
    {
        var content = command.Content?.Trim() ?? "";
        if (content.Length is 0 or > MaxLength)
            throw new ArgumentException($"A note must be between 1 and {MaxLength} characters.", nameof(command));
        if (command.MeetingDate is { } d && d > clock.Today)
            throw new ArgumentException("A meeting date cannot be in the future.", nameof(command));
        if (!await db.Students.AnyAsync(s => s.Id == command.StudentId, ct))
            throw new NotFoundException(nameof(Student), command.StudentId);

        var note = new TutorNote
        {
            StudentId = command.StudentId,
            AuthorId = command.AuthorId,
            Content = content,
            MeetingDate = command.MeetingDate,
            CreatedAtUtc = clock.UtcNow
        };
        db.TutorNotes.Add(note);
        await db.SaveChangesAsync(ct);
        return note.Id;
    }
}
