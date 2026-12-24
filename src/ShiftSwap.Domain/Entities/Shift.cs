namespace ShiftSwap.Domain.Entities;

public class Shift
{
    public static readonly TimeSpan MaxLength = TimeSpan.FromHours(16);
    public const int MaxPositionLength = 40;

    private Shift() { }

    public Shift(int teamId, int? employeeId, DateTimeOffset startsAt, DateTimeOffset endsAt, string position)
    {
        TeamId = teamId;
        Update(employeeId, startsAt, endsAt, position);
    }

    public int Id { get; private set; }
    public int TeamId { get; private set; }

    /// <summary>Null means an open shift that nobody has yet.</summary>
    public int? EmployeeId { get; private set; }
    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    public string Position { get; private set; } = "";

    /// <summary>Set instead of deleting the row, so past swaps can still show the shift.</summary>
    public DateTimeOffset? DeletedAt { get; private set; }

    public void Update(int? employeeId, DateTimeOffset startsAt, DateTimeOffset endsAt, string position)
    {
        if (endsAt <= startsAt)
            throw new InvalidInputException("A shift must end after it starts.");
        if (endsAt - startsAt > MaxLength)
            throw new InvalidInputException($"A shift can be at most {MaxLength.TotalHours:0} hours.");

        position = position.Trim();
        if (position.Length is 0 or > MaxPositionLength)
            throw new InvalidInputException($"Position must be 1 to {MaxPositionLength} characters.");

        EmployeeId = employeeId;
        StartsAt = startsAt.ToUniversalTime();
        EndsAt = endsAt.ToUniversalTime();
        Position = position;
    }

    public void AssignTo(int employeeId) => EmployeeId = employeeId;

    public void Delete(DateTimeOffset now) => DeletedAt = now;

    public bool HasStarted(DateTimeOffset now) => StartsAt <= now;
}
