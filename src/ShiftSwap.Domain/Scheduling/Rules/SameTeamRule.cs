namespace ShiftSwap.Domain.Scheduling.Rules;

public sealed class SameTeamRule : IScheduleRule
{
    public string Name => "same-team";

    public IEnumerable<string> Check(EmployeeSchedule schedule)
    {
        if (schedule.Shifts.Any(s => s.IsNew && s.TeamId != schedule.TeamId))
            yield return $"{schedule.EmployeeName} can only take shifts in their own team.";
    }
}
