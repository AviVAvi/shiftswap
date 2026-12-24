namespace ShiftSwap.Domain.Entities;

public enum LeaveType { Annual, Sick, Parental, Unpaid }

public enum LeaveStatus { Pending, Approved, Rejected, Cancelled }

/// <summary><c>Pending → Approved / Rejected / Cancelled</c>. Every other move throws.</summary>
public class LeaveRequest
{
    public const int MaxDays = 366;

    private LeaveRequest() { }

    public LeaveRequest(int employeeId, DateOnly fromDate, DateOnly toDate, LeaveType type, DateTimeOffset createdAt)
    {
        if (toDate < fromDate)
            throw new InvalidInputException("The last day can't be before the first day.");
        if (toDate.DayNumber - fromDate.DayNumber >= MaxDays)
            throw new InvalidInputException("A leave request can cover at most a year.");

        EmployeeId = employeeId;
        FromDate = fromDate;
        ToDate = toDate;
        Type = type;
        CreatedAt = createdAt;
    }

    public int Id { get; private set; }
    public int EmployeeId { get; private set; }
    public DateOnly FromDate { get; private set; }

    /// <summary>Last day of leave, inclusive.</summary>
    public DateOnly ToDate { get; private set; }
    public LeaveType Type { get; private set; }
    public LeaveStatus Status { get; private set; } = LeaveStatus.Pending;
    public int? DecidedById { get; private set; }
    public string? Comment { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public void Cancel(int actorId)
    {
        if (actorId != EmployeeId)
            throw new NotAllowedException("Only the person who asked for this leave can cancel it.");
        Move(LeaveStatus.Cancelled, "cancelled");
    }

    public void Approve(int managerId, string? comment) => Decide(LeaveStatus.Approved, "approved", managerId, comment);

    public void Reject(int managerId, string? comment) => Decide(LeaveStatus.Rejected, "rejected", managerId, comment);

    private void Decide(LeaveStatus to, string action, int managerId, string? comment)
    {
        if (managerId == EmployeeId)
            throw new NotAllowedException("You can't decide your own leave request. Ask another manager.");
        Move(to, action);
        DecidedById = managerId;
        Comment = comment;
    }

    private void Move(LeaveStatus to, string action)
    {
        if (Status != LeaveStatus.Pending)
            throw new InvalidStatusException("This leave request", Status, action);
        Status = to;
    }
}
