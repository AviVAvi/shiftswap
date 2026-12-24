using ShiftSwap.Domain;
using ShiftSwap.Domain.Entities;
using ShiftSwap.Domain.Scheduling;
using ShiftSwap.Domain.Scheduling.Rules;
using static ShiftSwap.UnitTests.Build;

namespace ShiftSwap.UnitTests;

public class NoOverlapRuleTests
{
    private readonly NoOverlapRule _rule = new();

    [Fact]
    public void Shifts_on_different_days_are_fine() =>
        Assert.Empty(_rule.Check(Schedule(Existing("2030-03-04 08:00", "2030-03-04 16:00"), Added("2030-03-05 08:00", "2030-03-05 16:00"))));

    [Fact]
    public void Back_to_back_shifts_do_not_overlap() =>
        Assert.Empty(_rule.Check(Schedule(Existing("2030-03-04 08:00", "2030-03-04 12:00"), Added("2030-03-04 12:00", "2030-03-04 16:00"))));

    [Fact]
    public void One_shared_minute_is_an_overlap() =>
        Assert.Single(_rule.Check(Schedule(Existing("2030-03-04 08:00", "2030-03-04 12:01"), Added("2030-03-04 12:00", "2030-03-04 16:00"))));

    [Fact]
    public void Overnight_shift_overlaps_an_early_start_the_next_day() =>
        Assert.Single(_rule.Check(Schedule(Existing("2030-03-04 22:00", "2030-03-05 06:00"), Added("2030-03-05 05:30", "2030-03-05 12:00"))));

    [Fact]
    public void A_short_shift_inside_a_long_one_does_not_hide_a_later_overlap() =>
        Assert.Equal(2, _rule.Check(Schedule(
            Added("2030-03-04 08:00", "2030-03-04 18:00"),
            Existing("2030-03-04 09:00", "2030-03-04 10:00"),
            Existing("2030-03-04 17:00", "2030-03-04 20:00"))).Count());

    [Fact]
    public void Old_problems_the_change_is_not_part_of_are_ignored() =>
        Assert.Empty(_rule.Check(Schedule(
            Existing("2030-03-04 08:00", "2030-03-04 16:00"),
            Existing("2030-03-04 12:00", "2030-03-04 20:00"),
            Added("2030-03-08 08:00", "2030-03-08 16:00"))));
}

public class RestRuleTests
{
    private readonly RestRule _rule = new(new ScheduleOptions());

    [Fact]
    public void Exactly_eleven_hours_is_enough() =>
        Assert.Empty(_rule.Check(Schedule(Existing("2030-03-04 13:00", "2030-03-04 21:00"), Added("2030-03-05 08:00", "2030-03-05 16:00"))));

    [Fact]
    public void One_minute_less_than_eleven_hours_is_not() =>
        Assert.Single(_rule.Check(Schedule(Existing("2030-03-04 13:00", "2030-03-04 21:01"), Added("2030-03-05 08:00", "2030-03-05 16:00"))));

    [Fact]
    public void Looks_both_ways_from_the_new_shift() =>
        Assert.Equal(2, _rule.Check(Schedule(
            Existing("2030-03-04 14:00", "2030-03-04 22:00"),
            Added("2030-03-05 08:00", "2030-03-05 16:00"),
            Existing("2030-03-05 23:00", "2030-03-06 06:00"))).Count());

    [Fact]
    public void Counts_rest_from_the_end_of_an_overnight_shift()
    {
        var night = Existing("2030-03-04 22:00", "2030-03-05 06:00");
        Assert.Empty(_rule.Check(Schedule(night, Added("2030-03-05 17:00", "2030-03-05 22:00"))));
        Assert.Single(_rule.Check(Schedule(night, Added("2030-03-05 16:00", "2030-03-05 22:00"))));
    }

    [Fact]
    public void Night_when_clocks_go_forward_is_an_hour_shorter()
    {
        // 31 March 2030: 21:00 to 08:00 looks like 11 hours but is 10.
        var evening = Existing("2030-03-30 13:00", "2030-03-30 21:00");
        Assert.Contains("10 hours", Assert.Single(_rule.Check(Schedule(evening, Added("2030-03-31 08:00", "2030-03-31 16:00")))));
        Assert.Empty(_rule.Check(Schedule(evening, Added("2030-03-31 09:00", "2030-03-31 16:00"))));
    }

    [Fact]
    public void Night_when_clocks_go_back_is_an_hour_longer() =>
        // 27 October 2030: 22:00 to 08:00 looks like 10 hours but is 11.
        Assert.Empty(_rule.Check(Schedule(Existing("2030-10-26 14:00", "2030-10-26 22:00"), Added("2030-10-27 08:00", "2030-10-27 16:00"))));

    [Fact]
    public void Leaves_overlaps_to_the_overlap_rule() =>
        Assert.Empty(_rule.Check(Schedule(Existing("2030-03-04 08:00", "2030-03-04 16:00"), Added("2030-03-04 12:00", "2030-03-04 20:00"))));

    [Fact]
    public void Minimum_is_configurable() =>
        Assert.Empty(new RestRule(new ScheduleOptions { MinRestHours = 8 }).Check(
            Schedule(Existing("2030-03-04 14:00", "2030-03-04 22:00"), Added("2030-03-05 06:00", "2030-03-05 14:00"))));
}

public class WeeklyHoursRuleTests
{
    private readonly WeeklyHoursRule _rule = new(new ScheduleOptions());

    private static ScheduledShift[] FourDays() =>
        [.. Enumerable.Range(4, 4).Select(day => Existing($"2030-03-0{day} 08:00", $"2030-03-0{day} 16:00"))];

    [Fact]
    public void Exactly_forty_hours_is_allowed() =>
        Assert.Empty(_rule.Check(Schedule([.. FourDays(), Added("2030-03-08 08:00", "2030-03-08 16:00")])));

    [Fact]
    public void One_minute_more_is_not() =>
        Assert.Single(_rule.Check(Schedule([.. FourDays(), Added("2030-03-08 08:00", "2030-03-08 16:01")])));

    [Fact]
    public void A_shift_in_the_next_week_does_not_count() =>
        Assert.Empty(_rule.Check(Schedule([.. FourDays(), Added("2030-03-11 08:00", "2030-03-11 20:00")])));

    [Fact]
    public void A_shift_over_sunday_midnight_is_split_between_both_weeks()
    {
        // 2 hours land in this week and 6 in the next.
        Assert.Empty(_rule.Check(Schedule([.. FourDays(), Existing("2030-03-08 08:00", "2030-03-08 14:00"), Added("2030-03-10 22:00", "2030-03-11 06:00")])));
        Assert.Single(_rule.Check(Schedule([.. FourDays(), Existing("2030-03-08 08:00", "2030-03-08 15:00"), Added("2030-03-10 22:00", "2030-03-11 06:00")])));
    }

    [Fact]
    public void Clock_change_counts_hours_really_worked()
    {
        // 22:00 to 06:00 on the night clocks go back is 9 hours. 32 + 9 = 41.
        var shifts = Enumerable.Range(21, 4).Select(day => Existing($"2030-10-{day} 08:00", $"2030-10-{day} 16:00"));
        Assert.Contains("41 hours", Assert.Single(_rule.Check(Schedule([.. shifts, Added("2030-10-26 22:00", "2030-10-27 06:00")]))));
    }
}

public class ApprovedLeaveRuleTests
{
    private readonly ApprovedLeaveRule _rule = new();

    [Fact]
    public void Shift_on_the_last_day_of_leave_clashes() =>
        Assert.Single(_rule.Check(Schedule(Added("2030-03-06 08:00", "2030-03-06 16:00")).With(Leave("2030-03-04", "2030-03-06"))));

    [Fact]
    public void Shift_the_day_after_leave_is_fine() =>
        Assert.Empty(_rule.Check(Schedule(Added("2030-03-07 00:00", "2030-03-07 08:00")).With(Leave("2030-03-04", "2030-03-06"))));

    [Fact]
    public void Night_shift_ending_on_the_first_morning_of_leave_clashes() =>
        Assert.Single(_rule.Check(Schedule(Added("2030-03-03 22:00", "2030-03-04 06:00")).With(Leave("2030-03-04", "2030-03-06"))));

    [Fact]
    public void Shift_ending_at_midnight_before_leave_is_fine() =>
        Assert.Empty(_rule.Check(Schedule(Added("2030-03-03 16:00", "2030-03-04 00:00")).With(Leave("2030-03-04", "2030-03-06"))));

    [Fact]
    public void New_leave_reports_every_shift_it_clashes_with() =>
        Assert.Equal(2, _rule.Check(Schedule(
            Existing("2030-03-04 08:00", "2030-03-04 16:00"),
            Existing("2030-03-05 08:00", "2030-03-05 16:00")).With(Leave("2030-03-04", "2030-03-06", isNew: true))).Count());
}

public class LeaveBalanceRuleTests
{
    private readonly LeaveBalanceRule _rule = new();

    [Fact]
    public void Exactly_the_remaining_days_is_allowed() =>
        // 20 weekdays used, 5 asked for, 25 allowed.
        Assert.Empty(_rule.Check(Schedule().With(Leave("2030-03-04", "2030-03-31"), Leave("2030-06-03", "2030-06-09", isNew: true))));

    [Fact]
    public void One_day_more_is_not() =>
        Assert.Contains("has 5 left", Assert.Single(_rule.Check(
            Schedule().With(Leave("2030-03-04", "2030-03-31"), Leave("2030-06-03", "2030-06-10", isNew: true)))));

    [Fact]
    public void Sick_leave_does_not_use_the_balance() =>
        Assert.Empty(_rule.Check(Schedule().With(Leave("2030-03-04", "2030-06-30", LeaveType.Sick, isNew: true))));

    [Fact]
    public void Each_calendar_year_has_its_own_balance()
    {
        // 23 December to 3 January: 7 weekdays in 2030 and 3 in 2031.
        var overNewYear = Leave("2030-12-23", "2031-01-03", isNew: true);
        Assert.Empty(_rule.Check(Schedule().With(Leave("2030-03-04", "2030-03-27"), overNewYear)));
        Assert.Contains("in 2030", Assert.Single(_rule.Check(Schedule().With(Leave("2030-03-04", "2030-03-28"), overNewYear))));
    }
}

public class SwapAndValidatorTests
{
    private static readonly ScheduleOptions Options = new();
    private readonly ScheduleValidator _validator = new(
        [new NoOverlapRule(), new RestRule(Options), new WeeklyHoursRule(Options), new ApprovedLeaveRule(), new LeaveBalanceRule(), new SameTeamRule()]);

    private static Shift Shift(int employeeId, string from, string to, int teamId = TeamId) => new(teamId, employeeId, At(from), At(to), "Barista");

    [Fact]
    public void Trade_on_the_same_day_is_judged_on_the_schedule_afterwards()
    {
        // Each would overlap their own shift if it were still there.
        var result = SwapPreview.Apply(Schedule(), Schedule() with { EmployeeId = 8, EmployeeName = "Amira" },
            Shift(7, "2030-03-04 06:30", "2030-03-04 14:30"), Shift(8, "2030-03-04 13:30", "2030-03-04 21:30"));
        Assert.Empty(_validator.Validate(result));
    }

    [Fact]
    public void Checks_both_people_and_returns_every_broken_rule()
    {
        var requester = Schedule(Existing("2030-03-05 22:00", "2030-03-06 06:00"));
        var colleague = (Schedule(Existing("2030-03-04 08:00", "2030-03-04 16:00")) with { EmployeeId = 8, EmployeeName = "Amira" })
            .With(Leave("2030-03-04", "2030-03-04"));

        var violations = _validator.Validate(SwapPreview.Apply(requester, colleague,
            Shift(7, "2030-03-04 12:00", "2030-03-04 20:00"), Shift(8, "2030-03-06 08:00", "2030-03-06 16:00")));

        Assert.Equal([("rest", 7), ("no-overlap", 8), ("leave", 8)], violations.Select(v => (v.Rule, v.EmployeeId)));
        Assert.Throws<RulesBrokenException>(() => _validator.EnsureValid(requester, colleague with { Shifts = [Added("2030-03-04 08:00", "2030-03-04 16:00")] }));
    }

    [Fact]
    public void A_shift_from_another_team_is_refused() =>
        Assert.Equal("same-team", Assert.Single(_validator.Validate(Schedule(Added("2030-03-04 08:00", "2030-03-04 16:00", teamId: 2)))).Rule);
}

public class TeamCalendarTests
{
    [Fact]
    public void Skipped_local_time_moves_forward() =>
        Assert.Equal(new DateTimeOffset(2030, 3, 31, 1, 30, 0, TimeSpan.Zero), At("2030-03-31 02:30")); // shows as 03:30

    [Theory]
    [InlineData("2030-03-04", "2030-03-04")]
    [InlineData("2030-03-10", "2030-03-04")]
    [InlineData("2030-03-11", "2030-03-11")]
    public void Weeks_start_on_monday(string date, string monday) =>
        Assert.Equal(DateOnly.Parse(monday), TeamCalendar.WeekStart(DateOnly.Parse(date)));
}
