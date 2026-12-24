namespace ShiftSwap.Domain.Scheduling.Rules;

public sealed class NoOverlapRule : IScheduleRule
{
    public string Name => "no-overlap";

    public IEnumerable<string> Check(EmployeeSchedule schedule)
    {
        var shifts = schedule.Shifts.OrderBy(s => s.StartsAt).ToArray();
        for (var i = 0; i < shifts.Length; i++)
        {
            for (var j = i + 1; j < shifts.Length && shifts[j].StartsAt < shifts[i].EndsAt; j++)
            {
                if (!shifts[i].IsNew && !shifts[j].IsNew) continue;
                yield return $"{schedule.EmployeeName} would have two shifts at once: "
                    + $"{schedule.Calendar.Describe(shifts[i].StartsAt, shifts[i].EndsAt)} and "
                    + $"{schedule.Calendar.Describe(shifts[j].StartsAt, shifts[j].EndsAt)}.";
            }
        }
    }
}
