using System.Globalization;

namespace ShiftSwap.Domain.Scheduling.Rules;

/// <summary>Weeks run Monday to Sunday in the team's time zone. A shift across midnight on Sunday counts in both.</summary>
public sealed class WeeklyHoursRule(ScheduleOptions options) : IScheduleRule
{
    public string Name => "weekly-hours";

    public IEnumerable<string> Check(EmployeeSchedule schedule)
    {
        var calendar = schedule.Calendar;
        var weeks = schedule.Shifts
            .Where(s => s.IsNew)
            .SelectMany(s => new[] { s.StartsAt, s.EndsAt.AddTicks(-1) })
            .Select(t => TeamCalendar.WeekStart(calendar.LocalDate(t)))
            .Distinct()
            .Order();

        foreach (var monday in weeks)
        {
            var from = calendar.StartOfDay(monday);
            var to = calendar.StartOfDay(monday.AddDays(7));
            var worked = schedule.Shifts.Aggregate(TimeSpan.Zero, (sum, s) => sum + Overlap(s, from, to));
            if (worked <= TimeSpan.FromHours(options.MaxWeeklyHours)) continue;

            yield return string.Create(CultureInfo.InvariantCulture,
                $"{schedule.EmployeeName} would work {worked.TotalHours:0.##} hours in the week of {monday:d MMM}. The maximum is {options.MaxWeeklyHours:0.##}.");
        }
    }

    private static TimeSpan Overlap(ScheduledShift shift, DateTimeOffset from, DateTimeOffset to)
    {
        var start = shift.StartsAt > from ? shift.StartsAt : from;
        var end = shift.EndsAt < to ? shift.EndsAt : to;
        return end > start ? end - start : TimeSpan.Zero;
    }
}
