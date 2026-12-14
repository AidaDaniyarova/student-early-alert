using System.ComponentModel.DataAnnotations;
using EarlyAlert.Application.Students;

namespace EarlyAlert.Web.Models;

public sealed record StudentDetailsViewModel(StudentDetail Student, IReadOnlyDictionary<string, string> Authors, AddNoteForm NewNote);

public sealed class AddNoteForm
{
    [Required(ErrorMessage = "Write a note before saving.")]
    [StringLength(4000)]
    [Display(Name = "Note")]
    public string? Content { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Meeting date (optional)")]
    public DateOnly? MeetingDate { get; set; }
}
