using System.Globalization;

namespace ShiftSwap.Domain.Scheduling.Rules;

/// <summary>Measures real elapsed time, so a night when clocks change is an hour shorter or longer than it looks.</summary>
public sealed class RestRule(ScheduleOptions options) : IScheduleRule
{
    public string Name => "rest";

    public IEnumerable<string> Check(EmployeeSchedule schedule)
    {
        var minimum = TimeSpan.FromHours(options.MinRestHours);
        var shifts = schedule.Shifts.OrderBy(s => s.StartsAt).ToArray();
        for (var i = 0; i < shifts.Length; i++)
        {
            for (var j = i + 1; j < shifts.Length; j++)
            {
                var rest = shifts[j].StartsAt - shifts[i].EndsAt;
                if (rest >= minimum) break; // sorted by start, so later shifts leave even more rest
                if (rest < TimeSpan.Zero) continue; // an overlap, which NoOverlapRule reports
                if (!shifts[i].IsNew && !shifts[j].IsNew) continue;
                yield return string.Create(CultureInfo.InvariantCulture,
                    $"{schedule.EmployeeName} would get {rest.TotalHours:0.##} hours' rest between ")
                    + $"{schedule.Calendar.Describe(shifts[i].StartsAt, shifts[i].EndsAt)} and "
                    + $"{schedule.Calendar.Describe(shifts[j].StartsAt, shifts[j].EndsAt)}. "
                    + string.Create(CultureInfo.InvariantCulture, $"The minimum is {options.MinRestHours:0.##}.");
            }
        }
    }
}
