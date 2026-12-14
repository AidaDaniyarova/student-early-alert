using EarlyAlert.Application.Abstractions;
using EarlyAlert.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EarlyAlert.Application.Alerts;

/// <param name="RestrictToTutorId">When set, the alert must belong to one of this tutor's tutees.</param>
public sealed record ChangeAlertStatusCommand(int AlertId, AlertStatus NewStatus, string? RestrictToTutorId = null) : ICommand<int>;

public sealed class ChangeAlertStatusHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<ChangeAlertStatusCommand, int>
{
    public async Task<int> HandleAsync(ChangeAlertStatusCommand command, CancellationToken ct)
    {
        var alert = await db.Alerts.Include(a => a.Student).FirstOrDefaultAsync(a => a.Id == command.AlertId, ct);

        // Same response for "missing" and "not yours", so ids of other tutors' alerts are not disclosed.
        if (alert is null || (command.RestrictToTutorId is not null && alert.Student.PersonalTutorId != command.RestrictToTutorId))
            throw new NotFoundException(nameof(Alert), command.AlertId);

        alert.Status = command.NewStatus;
        alert.ResolvedAtUtc = command.NewStatus == AlertStatus.Resolved ? clock.UtcNow : null;
        await db.SaveChangesAsync(ct);
        return alert.StudentId;
    }
}
