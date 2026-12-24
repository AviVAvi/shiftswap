using ShiftSwap.Domain;
using ShiftSwap.Domain.Entities;

namespace ShiftSwap.UnitTests;

public class LeaveStatusTests
{
    private const int Owner = 1, Manager = 9;

    private static LeaveRequest NewLeave() => new(Owner, new(2030, 3, 4), new(2030, 3, 5), LeaveType.Annual, DateTimeOffset.UnixEpoch);

    private static readonly Dictionary<string, Action<LeaveRequest>> Moves = new()
    {
        ["approve"] = l => l.Approve(Manager, "ok"),
        ["reject"] = l => l.Reject(Manager, "no"),
        ["cancel"] = l => l.Cancel(Owner),
    };

    [Theory]
    [InlineData("approve", LeaveStatus.Approved)]
    [InlineData("reject", LeaveStatus.Rejected)]
    [InlineData("cancel", LeaveStatus.Cancelled)]
    public void Pending_leave_can_move_once_and_then_never_again(string move, LeaveStatus expected)
    {
        var leave = NewLeave();
        Moves[move](leave);
        Assert.Equal(expected, leave.Status);
        foreach (var again in Moves.Values)
            Assert.Throws<InvalidStatusException>(() => again(leave));
        Assert.Equal(expected, leave.Status);
    }

    [Fact]
    public void Decision_records_who_and_why()
    {
        var leave = NewLeave();
        leave.Reject(Manager, "Too few people that week");
        Assert.Equal((Manager, "Too few people that week"), (leave.DecidedById, leave.Comment));
    }

    [Fact]
    public void Only_the_owner_can_cancel_and_nobody_decides_their_own()
    {
        Assert.Throws<NotAllowedException>(() => NewLeave().Cancel(2));
        Assert.Throws<NotAllowedException>(() => NewLeave().Approve(Owner, null));
        Assert.Throws<NotAllowedException>(() => NewLeave().Reject(Owner, null));
    }

    [Fact]
    public void Dates_must_be_in_order() =>
        Assert.Throws<InvalidInputException>(() => new LeaveRequest(Owner, new(2030, 3, 5), new(2030, 3, 4), LeaveType.Annual, default));
}

public class SwapStatusTests
{
    private const int Requester = 1, Colleague = 2, Manager = 9;

    private static readonly Dictionary<string, Action<SwapRequest>> Moves = new()
    {
        ["accept"] = s => s.Accept(Colleague),
        ["decline"] = s => s.Decline(Colleague),
        ["cancel"] = s => s.Cancel(Requester),
        ["approve"] = s => s.Approve(Manager, null),
        ["reject"] = s => s.Reject(Manager, null),
        ["shift-changed"] = s => s.CancelBecauseShiftChanged(),
    };

    private static SwapRequest In(SwapStatus status)
    {
        var swap = new SwapRequest(Requester, Colleague, 10, null, DateTimeOffset.UnixEpoch);
        string[] path = status switch
        {
            SwapStatus.Pending => [],
            SwapStatus.Accepted => ["accept"],
            SwapStatus.Declined => ["decline"],
            SwapStatus.Cancelled => ["cancel"],
            SwapStatus.Approved => ["accept", "approve"],
            _ => ["accept", "reject"],
        };
        foreach (var step in path) Moves[step](swap);
        return swap;
    }

    private static readonly Dictionary<(SwapStatus From, string Move), SwapStatus> Valid = new()
    {
        [(SwapStatus.Pending, "accept")] = SwapStatus.Accepted,
        [(SwapStatus.Pending, "decline")] = SwapStatus.Declined,
        [(SwapStatus.Pending, "cancel")] = SwapStatus.Cancelled,
        [(SwapStatus.Pending, "shift-changed")] = SwapStatus.Cancelled,
        [(SwapStatus.Accepted, "cancel")] = SwapStatus.Cancelled,
        [(SwapStatus.Accepted, "shift-changed")] = SwapStatus.Cancelled,
        [(SwapStatus.Accepted, "approve")] = SwapStatus.Approved,
        [(SwapStatus.Accepted, "reject")] = SwapStatus.Rejected,
    };

    public static TheoryData<SwapStatus, string> EveryMove()
    {
        var data = new TheoryData<SwapStatus, string>();
        foreach (var status in Enum.GetValues<SwapStatus>())
            foreach (var move in Moves.Keys)
                data.Add(status, move);
        return data;
    }

    [Theory, MemberData(nameof(EveryMove))]
    public void Every_status_and_move_is_either_in_the_flow_or_refused(SwapStatus from, string move)
    {
        var swap = In(from);
        if (Valid.TryGetValue((from, move), out var expected))
        {
            Moves[move](swap);
            Assert.Equal(expected, swap.Status);
        }
        else
        {
            Assert.Throws<InvalidStatusException>(() => Moves[move](swap));
            Assert.Equal(from, swap.Status);
        }
    }

    [Fact]
    public void Each_step_belongs_to_one_person()
    {
        Assert.Throws<NotAllowedException>(() => In(SwapStatus.Pending).Accept(Requester));
        Assert.Throws<NotAllowedException>(() => In(SwapStatus.Pending).Decline(Requester));
        Assert.Throws<NotAllowedException>(() => In(SwapStatus.Pending).Cancel(Colleague));
        Assert.Throws<NotAllowedException>(() => In(SwapStatus.Accepted).Approve(Requester, null));
        Assert.Throws<NotAllowedException>(() => In(SwapStatus.Accepted).Reject(Colleague, null));
    }

    [Fact]
    public void Swapping_with_yourself_is_refused() =>
        Assert.Throws<InvalidInputException>(() => new SwapRequest(1, 1, 10, null, default));
}
