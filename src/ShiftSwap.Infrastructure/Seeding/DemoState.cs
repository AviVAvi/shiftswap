namespace ShiftSwap.Infrastructure.Seeding;

/// <summary>Single row that records when the demo data was last written, so a public demo can reset itself.</summary>
public class DemoState
{
    public int Id { get; set; } = 1;
    public DateTimeOffset SeededAt { get; set; }
}
