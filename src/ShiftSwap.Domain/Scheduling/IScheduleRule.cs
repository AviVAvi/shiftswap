namespace ShiftSwap.Domain.Scheduling;

/// <summary>
/// One scheduling rule. To add one, implement this and register it in
/// <c>AddSchedulingRules</c>; nothing else has to change.
/// </summary>
public interface IScheduleRule
{
    /// <summary>One message per problem found; none if the schedule is fine.</summary>
    IEnumerable<string> Check(EmployeeSchedule schedule);

    /// <summary>Stable id that clients can rely on, e.g. <c>rest</c>.</summary>
    string Name { get; }
}
