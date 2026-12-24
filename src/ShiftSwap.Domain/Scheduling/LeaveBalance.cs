using ShiftSwap.Domain.Entities;

namespace ShiftSwap.Domain.Scheduling;

/// <summary>
/// Annual leave is an allowance per calendar year, spent on Mondays to Fridays. Other leave types are free.
/// </summary>
public static class LeaveBalance
{
    public static int DaysUsed(IEnumerable<ScheduledLeave> leave, int year) =>
        leave.Where(l => l.Type == LeaveType.Annual).Sum(l => CountWeekdays(l.FromDate, l.ToDate, year));

    public static int CountWeekdays(DateOnly from, DateOnly to, int year)
    {
        var first = Max(from, new DateOnly(year, 1, 1));
        var last = Min(to, new DateOnly(year, 12, 31));
        var days = 0;
        for (var day = first; day <= last; day = day.AddDays(1))
            if (day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
                days++;
        return days;
    }

    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;
    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;
}
