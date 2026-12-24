namespace ShiftSwap.Api.Setup;

public sealed class DemoOptions
{
    public bool Enabled { get; set; }

    /// <summary>For a public demo: wipe and rewrite the demo data when it gets this old. Null keeps it for good.</summary>
    public double? ResetAfterHours { get; set; }

    public TimeSpan? MaxAge => ResetAfterHours is { } hours ? TimeSpan.FromHours(hours) : null;
}
