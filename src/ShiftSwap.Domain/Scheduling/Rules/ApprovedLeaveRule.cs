namespace ShiftSwap.Domain.Scheduling.Rules;

/// <summary>Leave covers whole local days, so a night shift that ends on the first morning of leave also clashes.</summary>
public sealed class ApprovedLeaveRule : IScheduleRule
{
    public string Name => "leave";

    public IEnumerable<string> Check(EmployeeSchedule schedule)
    {
        var calendar = schedule.Calendar;
        foreach (var leave in schedule.Leave)
        {
            var from = calendar.StartOfDay(leave.FromDate);
            var to = calendar.StartOfDay(leave.ToDate.AddDays(1));
            foreach (var shift in schedule.Shifts.OrderBy(s => s.StartsAt))
            {
                if (!leave.IsNew && !shift.IsNew) continue;
                if (shift.StartsAt >= to || shift.EndsAt <= from) continue;
                yield return $"{schedule.EmployeeName} would have a shift on {calendar.Describe(shift.StartsAt, shift.EndsAt)} "
                    + $"during leave on {TeamCalendar.Describe(leave.FromDate, leave.ToDate)}.";
            }
        }
    }
}
