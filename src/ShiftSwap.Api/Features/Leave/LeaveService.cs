using Microsoft.EntityFrameworkCore;
using ShiftSwap.Api.Auth;
using ShiftSwap.Domain;
using ShiftSwap.Domain.Entities;
using ShiftSwap.Domain.Scheduling;
using ShiftSwap.Domain.Scheduling.Rules;
using ShiftSwap.Infrastructure;

namespace ShiftSwap.Api.Features.Leave;

public sealed class LeaveService(
    AppDbContext db, CurrentEmployee current, RowLocks locks, ScheduleReader schedules,
    ScheduleValidator validator, AuditLog audit, TimeProvider clock)
{
    private const int MaxListed = 200;

    /// <summary>Managers see the whole team, with rule warnings on what's pending. Everyone else sees their own.</summary>
    public async Task<List<LeaveDto>> ListAsync(CancellationToken ct)
    {
        var me = await current.GetAsync(ct);
        var team = await db.Employees.AsNoTracking().Where(e => e.TeamId == me.TeamId).ToDictionaryAsync(e => e.Id, ct);
        var visible = me.IsManager ? team.Keys.ToArray() : [me.Id];

        var requests = await db.LeaveRequests.AsNoTracking()
            .Where(l => visible.Contains(l.EmployeeId))
            .OrderByDescending(l => l.Status == LeaveStatus.Pending).ThenByDescending(l => l.CreatedAt).ThenByDescending(l => l.Id)
            .Take(MaxListed)
            .ToListAsync(ct);

        var result = new List<LeaveDto>(requests.Count);
        foreach (var leave in requests)
        {
            var warnings = me.IsManager && leave.Status == LeaveStatus.Pending
                ? validator.Validate(await PreviewAsync(leave, team[leave.EmployeeId], ct))
                : null;
            result.Add(LeaveDto.From(leave, team, warnings));
        }
        return result;
    }

    public async Task<LeaveDto> CreateAsync(LeaveInput input, CancellationToken ct)
    {
        var me = await current.GetAsync(ct);
        var calendar = await current.GetCalendarAsync(ct);
        var now = clock.GetUtcNow();
        var leave = new LeaveRequest(me.Id, input.FromDate!.Value, input.ToDate!.Value, input.Type!.Value, now);
        if (leave.Type != LeaveType.Sick && leave.FromDate < calendar.LocalDate(now))
            throw new InvalidInputException("Only sick leave can start in the past.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Locked so that two requests sent at once can't both pass the checks below.
        await locks.EmployeesAsync([me.Id], ct);

        var overlaps = await db.LeaveRequests.AnyAsync(l => l.EmployeeId == me.Id
            && (l.Status == LeaveStatus.Pending || l.Status == LeaveStatus.Approved)
            && l.FromDate <= leave.ToDate && l.ToDate >= leave.FromDate, ct);
        if (overlaps) throw new ConflictException("You already have leave booked or requested on some of these days.");

        // A clash with a shift doesn't stop the request, since the manager may move the shift. The balance does.
        var violations = validator.Validate(await PreviewAsync(leave, me, ct)).Where(v => v.Rule == LeaveBalanceRule.RuleName).ToArray();
        if (violations.Length > 0) throw new RulesBrokenException(violations);

        db.LeaveRequests.Add(leave);
        await db.SaveChangesAsync(ct);
        audit.Add(me, "leave.requested", nameof(LeaveRequest), leave.Id, $"Asked for {Describe(leave)}");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await ToDtoAsync(leave, ct);
    }

    public Task<LeaveDto> CancelAsync(int id, CancellationToken ct) => ChangeAsync(id, (me, _, leave) =>
    {
        leave.Cancel(me.Id);
        audit.Add(me, "leave.cancelled", nameof(LeaveRequest), leave.Id, $"Cancelled {Describe(leave)}");
        return Task.CompletedTask;
    }, ct);

    public Task<LeaveDto> RejectAsync(int id, string? comment, CancellationToken ct) => ChangeAsync(id, (me, owner, leave) =>
    {
        leave.Reject(me.Id, comment);
        audit.Add(me, "leave.rejected", nameof(LeaveRequest), leave.Id, $"Rejected {Describe(leave)} for {owner.Name}", comment);
        return Task.CompletedTask;
    }, ct);

    public Task<LeaveDto> ApproveAsync(int id, string? comment, CancellationToken ct) => ChangeAsync(id, async (me, owner, leave) =>
    {
        var preview = await PreviewAsync(leave, owner, ct);
        leave.Approve(me.Id, comment); // status first: "already decided" is a better answer than a broken rule
        validator.EnsureValid(preview);
        audit.Add(me, "leave.approved", nameof(LeaveRequest), leave.Id, $"Approved {Describe(leave)} for {owner.Name}", comment);
    }, ct);

    /// <summary>Locks the employee, then the request, and saves whatever <paramref name="change"/> did in one transaction.</summary>
    private async Task<LeaveDto> ChangeAsync(int id, Func<Employee, Employee, LeaveRequest, Task> change, CancellationToken ct)
    {
        var me = await current.GetAsync(ct);
        var ownerId = await db.LeaveRequests
            .Where(l => l.Id == id && db.Employees.Any(e => e.Id == l.EmployeeId && e.TeamId == me.TeamId))
            .Select(l => (int?)l.EmployeeId).SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException("The leave request");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var owner = (await locks.EmployeesAsync([ownerId], ct))[ownerId];
        var leave = await locks.LeaveAsync(id, ct);
        await change(me, owner, leave);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await ToDtoAsync(leave, ct);
    }

    /// <summary>The person's schedule as it would look with this leave approved.</summary>
    private async Task<EmployeeSchedule> PreviewAsync(LeaveRequest leave, Employee employee, CancellationToken ct)
    {
        var calendar = await current.GetCalendarAsync(ct);
        var (from, to) = (calendar.StartOfDay(leave.FromDate), calendar.StartOfDay(leave.ToDate.AddDays(1)));
        var schedule = (await schedules.LoadAsync([employee], calendar, from, to, [], ct))[employee.Id];
        return schedule with { Leave = [.. schedule.Leave, ScheduledLeave.From(leave, isNew: true)] };
    }

    private async Task<LeaveDto> ToDtoAsync(LeaveRequest leave, CancellationToken ct)
    {
        var ids = new[] { leave.EmployeeId, leave.DecidedById ?? leave.EmployeeId };
        var people = await db.Employees.AsNoTracking().Where(e => ids.Contains(e.Id)).ToDictionaryAsync(e => e.Id, ct);
        return LeaveDto.From(leave, people, violations: null);
    }

    private static string Describe(LeaveRequest leave) =>
        $"{leave.Type.ToString().ToLowerInvariant()} leave, {TeamCalendar.Describe(leave.FromDate, leave.ToDate)}";
}
