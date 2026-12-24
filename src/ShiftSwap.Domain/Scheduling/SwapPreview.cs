using ShiftSwap.Domain.Entities;

namespace ShiftSwap.Domain.Scheduling;

/// <summary>Works out both people's schedules as they would look after a swap.</summary>
public static class SwapPreview
{
    /// <param name="requester">Current schedule, without the shift being given away.</param>
    /// <param name="colleague">Current schedule, without the shift being given in return.</param>
    public static EmployeeSchedule[] Apply(EmployeeSchedule requester, EmployeeSchedule colleague, Shift offered, Shift? returned) =>
    [
        returned is null ? requester : Add(requester, returned),
        Add(colleague, offered),
    ];

    private static EmployeeSchedule Add(EmployeeSchedule schedule, Shift shift) =>
        schedule with { Shifts = [.. schedule.Shifts, ScheduledShift.From(shift, isNew: true)] };
}
