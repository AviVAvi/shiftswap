using ShiftSwap.Domain.Entities;

namespace ShiftSwap.Domain.Scheduling;

/// <param name="IsNew">True for what the change would add. Rules only report problems a new item is part of.</param>
public sealed record ScheduledShift(int TeamId, DateTimeOffset StartsAt, DateTimeOffset EndsAt, bool IsNew = false)
{
    public static ScheduledShift From(Shift shift, bool isNew = false) =>
        new(shift.TeamId, shift.StartsAt, shift.EndsAt, isNew);
}

public sealed record ScheduledLeave(DateOnly FromDate, DateOnly ToDate, LeaveType Type, bool IsNew = false)
{
    public static ScheduledLeave From(LeaveRequest leave, bool isNew = false) =>
        new(leave.FromDate, leave.ToDate, leave.Type, isNew);
}

/// <summary>One person's schedule <b>as it would look after a change</b>. This is all a rule gets to see.</summary>
public sealed record EmployeeSchedule(
    int EmployeeId,
    string EmployeeName,
    int TeamId,
    int AnnualLeaveDays,
    TeamCalendar Calendar,
    IReadOnlyList<ScheduledShift> Shifts,
    IReadOnlyList<ScheduledLeave> Leave);

public sealed record RuleViolation(string Rule, int EmployeeId, string EmployeeName, string Message);

public sealed class ScheduleOptions
{
    public double MinRestHours { get; set; } = 11;
    public double MaxWeeklyHours { get; set; } = 40;
}
