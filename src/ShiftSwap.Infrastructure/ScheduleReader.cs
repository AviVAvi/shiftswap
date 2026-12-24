using Microsoft.EntityFrameworkCore;
using ShiftSwap.Domain.Entities;
using ShiftSwap.Domain.Scheduling;

namespace ShiftSwap.Infrastructure;

/// <summary>Loads the part of people's schedules that the rules need to judge a change.</summary>
public sealed class ScheduleReader(AppDbContext db)
{
    // Covers the whole local week on both sides of a change, plus the longest possible rest gap.
    private static readonly TimeSpan Margin = TimeSpan.FromDays(8);

    /// <param name="withoutShiftIds">Shifts the change moves or edits, so the result is the schedule without them.</param>
    public async Task<IReadOnlyDictionary<int, EmployeeSchedule>> LoadAsync(
        IReadOnlyCollection<Employee> employees,
        TeamCalendar calendar,
        DateTimeOffset from,
        DateTimeOffset to,
        IReadOnlyCollection<int> withoutShiftIds,
        CancellationToken ct)
    {
        var ids = employees.Select(e => e.Id).ToArray();
        var (windowStart, windowEnd) = ((from - Margin).ToUniversalTime(), (to + Margin).ToUniversalTime());

        var shifts = await db.Shifts.AsNoTracking()
            .Where(s => s.EmployeeId != null && ids.Contains(s.EmployeeId.Value))
            .Where(s => s.StartsAt < windowEnd && s.EndsAt > windowStart)
            .Where(s => !withoutShiftIds.Contains(s.Id))
            .ToListAsync(ct);

        // From the start of the year, because the balance rule adds up the whole year.
        var leaveFrom = new DateOnly(calendar.LocalDate(from).Year, 1, 1);
        var leave = await db.LeaveRequests.AsNoTracking()
            .Where(l => ids.Contains(l.EmployeeId) && l.Status == LeaveStatus.Approved && l.ToDate >= leaveFrom)
            .ToListAsync(ct);

        return employees.ToDictionary(e => e.Id, e => new EmployeeSchedule(
            e.Id, e.Name, e.TeamId, e.AnnualLeaveDays, calendar,
            [.. shifts.Where(s => s.EmployeeId == e.Id).Select(s => ScheduledShift.From(s))],
            [.. leave.Where(l => l.EmployeeId == e.Id).Select(l => ScheduledLeave.From(l))]));
    }
}
