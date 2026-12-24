namespace ShiftSwap.Domain.Scheduling;

public sealed class ScheduleValidator(IEnumerable<IScheduleRule> rules)
{
    private readonly IScheduleRule[] _rules = [.. rules];

    /// <summary>Runs every rule on every schedule and returns all the problems, not just the first.</summary>
    public IReadOnlyList<RuleViolation> Validate(params IEnumerable<EmployeeSchedule> schedules) =>
    [
        .. from schedule in schedules
           from rule in _rules
           from message in rule.Check(schedule)
           select new RuleViolation(rule.Name, schedule.EmployeeId, schedule.EmployeeName, message)
    ];

    public void EnsureValid(params IEnumerable<EmployeeSchedule> schedules)
    {
        var violations = Validate(schedules);
        if (violations.Count > 0)
            throw new RulesBrokenException(violations);
    }
}
