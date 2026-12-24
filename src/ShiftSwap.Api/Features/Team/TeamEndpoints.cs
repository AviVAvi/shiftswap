using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using ShiftSwap.Api.Auth;
using ShiftSwap.Domain.Entities;
using ShiftSwap.Domain.Scheduling;
using ShiftSwap.Infrastructure;

namespace ShiftSwap.Api.Features.Team;

public record TeamDto(int Id, string Name, string TimeZone);

/// <param name="Pending">Days asked for but not decided. Not yet taken off <paramref name="Remaining"/>.</param>
public record LeaveBalanceDto(int Year, int Allowance, int Used, int Pending, int Remaining);

public record MeDto(int Id, string Name, string Email, EmployeeRole Role, TeamDto Team, IReadOnlyList<LeaveBalanceDto> LeaveBalances);

public record EmployeeDto(int Id, string Name, EmployeeRole Role);

public static class TeamEndpoints
{
    public static void MapTeam(this IEndpointRouteBuilder api)
    {
        api.MapGet("/me", async (CurrentEmployee current, ClaimsPrincipal user, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var me = await current.GetAsync(ct);
            var team = await current.GetTeamAsync(ct);
            var year = (await current.GetCalendarAsync(ct)).LocalDate(clock.GetUtcNow()).Year;

            var leave = await db.LeaveRequests.AsNoTracking()
                .Where(l => l.EmployeeId == me.Id && (l.Status == LeaveStatus.Approved || l.Status == LeaveStatus.Pending))
                .ToListAsync(ct);
            var approved = leave.Where(l => l.Status == LeaveStatus.Approved).Select(l => ScheduledLeave.From(l)).ToArray();
            var pending = leave.Where(l => l.Status == LeaveStatus.Pending).Select(l => ScheduledLeave.From(l)).ToArray();

            LeaveBalanceDto Balance(int y)
            {
                var used = LeaveBalance.DaysUsed(approved, y);
                return new(y, me.AnnualLeaveDays, used, LeaveBalance.DaysUsed(pending, y), Math.Max(0, me.AnnualLeaveDays - used));
            }

            return new MeDto(me.Id, me.Name, user.FindFirstValue(ClaimTypes.Email) ?? "", me.Role,
                new TeamDto(team.Id, team.Name, team.TimeZone), [Balance(year), Balance(year + 1)]);
        }).WithTags("Team");

        api.MapGet("/employees", async (CurrentEmployee current, AppDbContext db, CancellationToken ct) =>
        {
            var me = await current.GetAsync(ct);
            return await db.Employees.AsNoTracking()
                .Where(e => e.TeamId == me.TeamId)
                .OrderBy(e => e.Name)
                .Select(e => new EmployeeDto(e.Id, e.Name, e.Role))
                .ToListAsync(ct);
        }).WithTags("Team");
    }
}
