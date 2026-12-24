using Microsoft.EntityFrameworkCore;
using ShiftSwap.Api.Auth;
using ShiftSwap.Domain;
using ShiftSwap.Domain.Entities;
using ShiftSwap.Domain.Scheduling;
using ShiftSwap.Infrastructure;

namespace ShiftSwap.Api.Features.Shifts;

public sealed class ShiftService(
    AppDbContext db, CurrentEmployee current, RowLocks locks, ScheduleReader schedules,
    ScheduleValidator validator, AuditLog audit, TimeProvider clock)
{
    private const int MaxRangeDays = 62;

    /// <summary>Shifts that start on the given local days, both ends included.</summary>
    public async Task<List<ShiftDto>> ListAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (to < from) throw new InvalidInputException("'to' can't be before 'from'.");
        if (to.DayNumber - from.DayNumber >= MaxRangeDays) throw new InvalidInputException($"Ask for at most {MaxRangeDays} days at a time.");

        var me = await current.GetAsync(ct);
        var calendar = await current.GetCalendarAsync(ct);
        var (start, end) = (calendar.StartOfDay(from), calendar.StartOfDay(to.AddDays(1)));
        return await db.Shifts.AsNoTracking()
            .Where(s => s.TeamId == me.TeamId && s.StartsAt >= start && s.StartsAt < end)
            .OrderBy(s => s.StartsAt).ThenBy(s => s.Id)
            .Select(s => new ShiftDto(s.Id, s.EmployeeId, s.StartsAt, s.EndsAt, s.Position))
            .ToListAsync(ct);
    }

    public async Task<ShiftDto> CreateAsync(ShiftInput input, CancellationToken ct)
    {
        var manager = await current.GetAsync(ct);
        var shift = new Shift(manager.TeamId, input.EmployeeId, input.StartsAt!.Value, input.EndsAt!.Value, input.Position);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var assignee = await LockAssigneeAsync([input.EmployeeId], input.EmployeeId, manager.TeamId, ct);
        await EnsureFitsAsync(shift, assignee, ct);

        db.Shifts.Add(shift);
        await db.SaveChangesAsync(ct); // assigns the id the audit entry needs
        audit.Add(manager, "shift.created", nameof(Shift), shift.Id, $"Created {await DescribeAsync(shift, assignee, ct)}");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ShiftDto.From(shift);
    }

    public async Task<ShiftDto> UpdateAsync(int id, ShiftInput input, CancellationToken ct)
    {
        var manager = await current.GetAsync(ct);
        var before = await FindAsync(id, manager.TeamId, ct);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var assignee = await LockAssigneeAsync([before.EmployeeId, input.EmployeeId], input.EmployeeId, manager.TeamId, ct);
        var shift = await LockUnchangedAsync(before, ct);

        shift.Update(input.EmployeeId, input.StartsAt!.Value, input.EndsAt!.Value, input.Position);
        if (db.Entry(shift).State == EntityState.Unchanged) return ShiftDto.From(shift);

        await EnsureFitsAsync(shift, assignee, ct);
        audit.Add(manager, "shift.updated", nameof(Shift), shift.Id, $"Changed a shift to {await DescribeAsync(shift, assignee, ct)}");
        await CancelOpenSwapsAsync(manager, shift.Id, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ShiftDto.From(shift);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var manager = await current.GetAsync(ct);
        var before = await FindAsync(id, manager.TeamId, ct);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var assignee = await LockAssigneeAsync([before.EmployeeId], before.EmployeeId, manager.TeamId, ct);
        var shift = await LockUnchangedAsync(before, ct);

        shift.Delete(clock.GetUtcNow());
        audit.Add(manager, "shift.deleted", nameof(Shift), shift.Id, $"Deleted {await DescribeAsync(shift, assignee, ct)}");
        await CancelOpenSwapsAsync(manager, shift.Id, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private async Task<Shift> FindAsync(int id, int teamId, CancellationToken ct) =>
        await db.Shifts.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id && s.TeamId == teamId, ct)
        ?? throw new NotFoundException("The shift");

    private async Task<Employee?> LockAssigneeAsync(int?[] toLock, int? assigneeId, int teamId, CancellationToken ct)
    {
        var locked = await locks.EmployeesAsync(toLock.OfType<int>(), ct);
        if (assigneeId is null) return null;
        return locked.TryGetValue(assigneeId.Value, out var assignee) && assignee.TeamId == teamId
            ? assignee
            : throw new NotFoundException("The employee");
    }

    /// <summary>
    /// The employees to lock came from an unlocked read. If the shift changed hands since then, the wrong
    /// people are locked, so stop instead of saving on top of it.
    /// </summary>
    private async Task<Shift> LockUnchangedAsync(Shift before, CancellationToken ct)
    {
        var shift = (await locks.ShiftsAsync([before.Id], ct))[before.Id];
        if (shift.DeletedAt is not null) throw new NotFoundException("The shift");
        if (shift.EmployeeId != before.EmployeeId)
            throw new ConflictException("Someone else just reassigned this shift. Reload and try again.");
        return shift;
    }

    private async Task EnsureFitsAsync(Shift shift, Employee? assignee, CancellationToken ct)
    {
        if (assignee is null) return;
        var loaded = await schedules.LoadAsync([assignee], await current.GetCalendarAsync(ct), shift.StartsAt, shift.EndsAt, [shift.Id], ct);
        var schedule = loaded[assignee.Id];
        validator.EnsureValid(schedule with { Shifts = [.. schedule.Shifts, ScheduledShift.From(shift, isNew: true)] });
    }

    private async Task CancelOpenSwapsAsync(Employee manager, int shiftId, CancellationToken ct)
    {
        foreach (var swap in await locks.SwapsTouchingAsync([shiftId], swapId: null, ct))
        {
            swap.CancelBecauseShiftChanged();
            audit.Add(manager, "swap.cancelled", nameof(SwapRequest), swap.Id, "Swap cancelled because one of its shifts changed");
        }
    }

    private async Task<string> DescribeAsync(Shift shift, Employee? assignee, CancellationToken ct)
    {
        var calendar = await current.GetCalendarAsync(ct);
        return $"{shift.Position}, {calendar.Describe(shift.StartsAt, shift.EndsAt)}, {assignee?.Name ?? "open shift"}";
    }
}
