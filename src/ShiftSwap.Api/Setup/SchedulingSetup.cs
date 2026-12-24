using Microsoft.Extensions.Options;
using ShiftSwap.Domain.Scheduling;
using ShiftSwap.Domain.Scheduling.Rules;

namespace ShiftSwap.Api.Setup;

public static class SchedulingSetup
{
    /// <summary>To add a rule, write the class and add one line here.</summary>
    public static IServiceCollection AddSchedulingRules(this IServiceCollection services)
    {
        services.AddOptions<ScheduleOptions>().BindConfiguration("Scheduling")
            .Validate(o => o.MinRestHours is >= 0 and <= 24, "Scheduling:MinRestHours must be 0 to 24.")
            .Validate(o => o.MaxWeeklyHours is > 0 and <= 168, "Scheduling:MaxWeeklyHours must be 1 to 168.")
            .ValidateOnStart();
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<ScheduleOptions>>().Value);

        services.AddSingleton<IScheduleRule, NoOverlapRule>();
        services.AddSingleton<IScheduleRule, RestRule>();
        services.AddSingleton<IScheduleRule, WeeklyHoursRule>();
        services.AddSingleton<IScheduleRule, ApprovedLeaveRule>();
        services.AddSingleton<IScheduleRule, LeaveBalanceRule>();
        services.AddSingleton<IScheduleRule, SameTeamRule>();

        services.AddSingleton<ScheduleValidator>();
        return services;
    }
}
