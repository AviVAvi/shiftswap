namespace ShiftSwap.Domain.Entities;

public enum SwapStatus { Pending, Accepted, Declined, Approved, Rejected, Cancelled }

/// <summary>
/// <c>Pending → Accepted → Approved / Rejected</c>. The colleague can decline while it's pending, and
/// the requester can cancel until a manager decides. Every other move throws.
/// </summary>
public class SwapRequest
{
    private SwapRequest() { }

    public SwapRequest(int requesterId, int colleagueId, int offeredShiftId, int? returnShiftId, DateTimeOffset createdAt)
    {
        if (requesterId == colleagueId)
            throw new InvalidInputException("Pick a colleague, not yourself.");

        RequesterId = requesterId;
        ColleagueId = colleagueId;
        OfferedShiftId = offeredShiftId;
        ReturnShiftId = returnShiftId;
        CreatedAt = createdAt;
    }

    public int Id { get; private set; }
    public int RequesterId { get; private set; }
    public int ColleagueId { get; private set; }
    public int OfferedShiftId { get; private set; }

    /// <summary>Null means the colleague simply covers the offered shift.</summary>
    public int? ReturnShiftId { get; private set; }
    public SwapStatus Status { get; private set; } = SwapStatus.Pending;
    public int? DecidedById { get; private set; }
    public string? Comment { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public bool IsActive => Status is SwapStatus.Pending or SwapStatus.Accepted;

    public int[] ShiftIds => ReturnShiftId is { } id ? [OfferedShiftId, id] : [OfferedShiftId];

    public void Accept(int actorId)
    {
        RequireColleague(actorId);
        Move(SwapStatus.Accepted, "accepted", SwapStatus.Pending);
    }

    public void Decline(int actorId)
    {
        RequireColleague(actorId);
        Move(SwapStatus.Declined, "declined", SwapStatus.Pending);
    }

    public void Cancel(int actorId)
    {
        if (actorId != RequesterId)
            throw new NotAllowedException("Only the person who asked for this swap can cancel it.");
        Move(SwapStatus.Cancelled, "cancelled", SwapStatus.Pending, SwapStatus.Accepted);
    }

    /// <summary>One of the shifts was edited, reassigned or deleted, so what people agreed to no longer exists.</summary>
    public void CancelBecauseShiftChanged()
    {
        Move(SwapStatus.Cancelled, "cancelled", SwapStatus.Pending, SwapStatus.Accepted);
        Comment = "Cancelled automatically because one of the shifts changed.";
    }

    public void Approve(int managerId, string? comment) => Decide(SwapStatus.Approved, "approved", managerId, comment);

    public void Reject(int managerId, string? comment) => Decide(SwapStatus.Rejected, "rejected", managerId, comment);

    private void Decide(SwapStatus to, string action, int managerId, string? comment)
    {
        if (managerId == RequesterId || managerId == ColleagueId)
            throw new NotAllowedException("You can't decide a swap you're part of. Ask another manager.");
        Move(to, action, SwapStatus.Accepted);
        DecidedById = managerId;
        Comment = comment;
    }

    private void RequireColleague(int actorId)
    {
        if (actorId != ColleagueId)
            throw new NotAllowedException("Only the colleague who was asked can answer this swap.");
    }

    private void Move(SwapStatus to, string action, params ReadOnlySpan<SwapStatus> allowedFrom)
    {
        if (!allowedFrom.Contains(Status))
            throw new InvalidStatusException("This swap request", Status, action);
        Status = to;
    }
}
