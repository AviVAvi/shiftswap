using ShiftSwap.Domain.Entities;
using ShiftSwap.Domain.Scheduling;

namespace ShiftSwap.UnitTests;

/// <summary>Short ways to write schedules in tests. All times are Stockholm wall-clock time.</summary>
internal static class Build
{
    public static readonly TeamCalendar Stockholm = TeamCalendar.For("Europe/Stockholm");
    public const int TeamId = 1;

    public static DateTimeOffset At(string local)
    {
        var time = DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture);
        return Stockholm.ToUtc(DateOnly.FromDateTime(time), TimeOnly.FromDateTime(time));
    }

    public static ScheduledShift Existing(string from, string to) => new(TeamId, At(from), At(to));

    public static ScheduledShift Added(string from, string to, int teamId = TeamId) => new(teamId, At(from), At(to), IsNew: true);

    public static ScheduledLeave Leave(string from, string to, LeaveType type = LeaveType.Annual, bool isNew = false) =>
        new(DateOnly.Parse(from), DateOnly.Parse(to), type, isNew);

    public static EmployeeSchedule Schedule(params ScheduledShift[] shifts) =>
        new(7, "Elin", TeamId, 25, Stockholm, shifts, []);

    public static EmployeeSchedule With(this EmployeeSchedule schedule, params ScheduledLeave[] leave) => schedule with { Leave = leave };
}
