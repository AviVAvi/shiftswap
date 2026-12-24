using ShiftSwap.Domain.Entities;

namespace ShiftSwap.Domain.Scheduling.Rules;

public sealed class LeaveBalanceRule : IScheduleRule
{
    public const string RuleName = "leave-balance";

    public string Name => RuleName;

    public IEnumerable<string> Check(EmployeeSchedule schedule)
    {
        var requested = schedule.Leave.Where(l => l.IsNew && l.Type == LeaveType.Annual).ToArray();
        if (requested.Length == 0) yield break;

        for (var year = requested.Min(l => l.FromDate.Year); year <= requested.Max(l => l.ToDate.Year); year++)
        {
            var asked = LeaveBalance.DaysUsed(requested, year);
            var remaining = schedule.AnnualLeaveDays - LeaveBalance.DaysUsed(schedule.Leave.Where(l => !l.IsNew), year);
            if (asked > remaining)
                yield return $"{schedule.EmployeeName} asked for {asked} days of annual leave in {year} but has {Math.Max(0, remaining)} left.";
        }
    }
}
