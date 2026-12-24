using Microsoft.EntityFrameworkCore;
using ShiftSwap.Api.Auth;
using ShiftSwap.Domain;
using ShiftSwap.Domain.Entities;
using ShiftSwap.Domain.Scheduling;
using ShiftSwap.Infrastructure;

namespace ShiftSwap.Api.Features.Swaps;

public sealed class SwapService(
    AppDbContext db, CurrentEmployee current, RowLocks locks, ScheduleReader schedules,
    ScheduleValidator validator, AuditLog audit, TimeProvider clock)
{
    private const int MaxListed = 200;

    /// <summary>
    /// Managers see the whole team, with rule warnings on open requests. Everyone else sees swaps they are part
    /// of, without warnings, because a warning can reveal a colleague's leave.
    /// </summary>
    public async Task<List<SwapDto>> ListAsync(CancellationToken ct)
    {
        var me = await current.GetAsync(ct);
        var team = await db.Employees.AsNoTracking().Where(e => e.TeamId == me.TeamId).ToDictionaryAsync(e => e.Id, ct);

        var query = db.SwapRequests.AsNoTracking();
        if (me.IsManager)
        {
            var ids = team.Keys.ToArray();
            query = query.Where(s => ids.Contains(s.RequesterId));
        }
        else
        {
            query = query.Where(s => s.RequesterId == me.Id || s.ColleagueId == me.Id);
        }

        var swaps = await query
            .OrderByDescending(s => s.Status == SwapStatus.Pending || s.Status == SwapStatus.Accepted)
            .ThenByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id)
            .Take(MaxListed)
            .ToListAsync(ct);

        var shiftIds = swaps.SelectMany(s => s.ShiftIds).Distinct().ToArray();
        var shifts = await db.Shifts.AsNoTracking().IgnoreQueryFilters().Where(s => shiftIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);

        var result = new List<SwapDto>(swaps.Count);
        foreach (var swap in swaps)
        {
            var warnings = me.IsManager && swap.IsActive
                ? validator.Validate(await PreviewAsync(swap, team[swap.RequesterId], team[swap.ColleagueId], shifts, ct))
                : null;
            result.Add(SwapDto.From(swap, team, shifts, warnings));
        }
        return result;
    }

    public async Task<SwapDto> CreateAsync(SwapInput input, CancellationToken ct)
    {
        var me = await current.GetAsync(ct);
        var now = clock.GetUtcNow();
        var swap = new SwapRequest(me.Id, input.ColleagueId, input.OfferedShiftId, input.ReturnShiftId, now);

        var colleague = await db.Employees.AsNoTracking().SingleOrDefaultAsync(e => e.Id == input.ColleagueId && e.TeamId == me.TeamId, ct)
            ?? throw new NotFoundException("The colleague");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Holding the shifts means they can't be reassigned or offered twice between these checks and the save.
        var shifts = await locks.ShiftsAsync(swap.ShiftIds, ct);
        var offered = Require(shifts, swap.OfferedShiftId, me.TeamId);
        if (offered.EmployeeId != me.Id) throw new NotAllowedException("You can only offer your own shifts.");
        EnsureNotStarted(offered, now);
        if (swap.ReturnShiftId is { } returnId)
        {
            var returned = Require(shifts, returnId, me.TeamId);
            if (returned.EmployeeId != colleague.Id) throw new InvalidInputException($"That shift doesn't belong to {colleague.Name}.");
            EnsureNotStarted(returned, now);
        }
        if (await db.SwapRequests.AnyAsync(s => s.OfferedShiftId == offered.Id && (s.Status == SwapStatus.Pending || s.Status == SwapStatus.Accepted), ct))
            throw new ConflictException("You already have an open request for this shift. Cancel that one first.");

        db.SwapRequests.Add(swap);
        await db.SaveChangesAsync(ct);
        audit.Add(me, "swap.requested", nameof(SwapRequest), swap.Id, $"Asked {colleague.Name} to {await DescribeAsync(swap, shifts, ct)}");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return SwapDto.From(swap, new Dictionary<int, Employee> { [me.Id] = me, [colleague.Id] = colleague }, shifts, violations: null);
    }

    public Task<SwapDto> AcceptAsync(int id, CancellationToken ct) =>
        AnswerAsync(id, "swap.accepted", "Accepted", (swap, me) => swap.Accept(me.Id), null, ct);

    public Task<SwapDto> DeclineAsync(int id, CancellationToken ct) =>
        AnswerAsync(id, "swap.declined", "Declined", (swap, me) => swap.Decline(me.Id), null, ct);

    public Task<SwapDto> CancelAsync(int id, CancellationToken ct) =>
        AnswerAsync(id, "swap.cancelled", "Cancelled", (swap, me) => swap.Cancel(me.Id), null, ct);

    public Task<SwapDto> RejectAsync(int id, string? comment, CancellationToken ct) =>
        AnswerAsync(id, "swap.rejected", "Rejected", (swap, me) => swap.Reject(me.Id, comment), comment, ct);

    /// <summary>
    /// The step that needs care. Two approvals can each be fine alone but clash together, so the rules run
    /// again after both people's rows are locked, and everything is saved in the same transaction.
    /// </summary>
    public async Task<SwapDto> ApproveAsync(int id, string? comment, CancellationToken ct)
    {
        var me = await current.GetAsync(ct);
        var found = await FindAsync(id, me, ct); // who and which shifts never change, so an unlocked read is enough here

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var people = await locks.EmployeesAsync([found.RequesterId, found.ColleagueId], ct);
        var shifts = await locks.ShiftsAsync(found.ShiftIds, ct);
        var openSwaps = await locks.SwapsTouchingAsync(found.ShiftIds, id, ct);

        var swap = openSwaps.Single(s => s.Id == id);
        swap.Approve(me.Id, comment);

        var now = clock.GetUtcNow();
        var offered = shifts[swap.OfferedShiftId];
        var returned = swap.ReturnShiftId is { } returnId ? shifts[returnId] : null;
        EnsureNotStarted(offered, now);
        if (returned is not null) EnsureNotStarted(returned, now);

        validator.EnsureValid(await PreviewAsync(swap, people[swap.RequesterId], people[swap.ColleagueId], shifts, ct));

        offered.AssignTo(swap.ColleagueId);
        returned?.AssignTo(swap.RequesterId);
        audit.Add(me, "swap.approved", nameof(SwapRequest), swap.Id,
            $"Approved {people[swap.RequesterId].Name}'s request for {people[swap.ColleagueId].Name} to {await DescribeAsync(swap, shifts, ct)}", comment);

        // Other open requests for these shifts were agreed with someone who no longer has them.
        foreach (var other in openSwaps.Where(s => s.Id != id))
        {
            other.CancelBecauseShiftChanged();
            audit.Add(me, "swap.cancelled", nameof(SwapRequest), other.Id, "Swap cancelled because one of its shifts changed");
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await ToDtoAsync(swap, ct);
    }

    /// <summary>Status changes that leave the schedule alone. Locking the request is enough.</summary>
    private async Task<SwapDto> AnswerAsync(int id, string action, string verb, Action<SwapRequest, Employee> change, string? comment, CancellationToken ct)
    {
        var me = await current.GetAsync(ct);
        await FindAsync(id, me, ct);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var swap = await locks.SwapAsync(id, ct);
        change(swap, me);

        var ids = swap.ShiftIds;
        var shifts = await db.Shifts.AsNoTracking().IgnoreQueryFilters().Where(s => ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
        audit.Add(me, action, nameof(SwapRequest), swap.Id, $"{verb} the request to {await DescribeAsync(swap, shifts, ct)}", comment);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await ToDtoAsync(swap, ct);
    }

    private async Task<SwapRequest> FindAsync(int id, Employee me, CancellationToken ct) =>
        await db.SwapRequests.AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == id && db.Employees.Any(e => e.Id == s.RequesterId && e.TeamId == me.TeamId), ct)
        ?? throw new NotFoundException("The swap request");

    /// <summary>Both people's schedules as they would look after the swap.</summary>
    private async Task<EmployeeSchedule[]> PreviewAsync(
        SwapRequest swap, Employee requester, Employee colleague, IReadOnlyDictionary<int, Shift> shifts, CancellationToken ct)
    {
        var moving = swap.ShiftIds.Select(id => shifts[id]).ToArray();
        var before = await schedules.LoadAsync([requester, colleague], await current.GetCalendarAsync(ct),
            moving.Min(s => s.StartsAt), moving.Max(s => s.EndsAt), swap.ShiftIds, ct);
        return SwapPreview.Apply(before[requester.Id], before[colleague.Id], moving[0], moving.ElementAtOrDefault(1));
    }

    private async Task<SwapDto> ToDtoAsync(SwapRequest swap, CancellationToken ct)
    {
        var ids = new[] { swap.RequesterId, swap.ColleagueId, swap.DecidedById ?? swap.RequesterId };
        var people = await db.Employees.AsNoTracking().Where(e => ids.Contains(e.Id)).ToDictionaryAsync(e => e.Id, ct);
        var shiftIds = swap.ShiftIds;
        var shifts = await db.Shifts.AsNoTracking().IgnoreQueryFilters().Where(s => shiftIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
        return SwapDto.From(swap, people, shifts, violations: null);
    }

    private async Task<string> DescribeAsync(SwapRequest swap, IReadOnlyDictionary<int, Shift> shifts, CancellationToken ct)
    {
        var calendar = await current.GetCalendarAsync(ct);
        string Text(int id) => calendar.Describe(shifts[id].StartsAt, shifts[id].EndsAt);
        return swap.ReturnShiftId is { } returnId
            ? $"trade {Text(returnId)} for {Text(swap.OfferedShiftId)}"
            : $"take {Text(swap.OfferedShiftId)}";
    }

    private static Shift Require(IReadOnlyDictionary<int, Shift> shifts, int id, int teamId) =>
        shifts.TryGetValue(id, out var shift) && shift.TeamId == teamId && shift.DeletedAt is null
            ? shift
            : throw new NotFoundException("The shift");

    private static void EnsureNotStarted(Shift shift, DateTimeOffset now)
    {
        if (shift.HasStarted(now)) throw new ConflictException("One of the shifts has already started, so it can't be swapped.");
    }
}
