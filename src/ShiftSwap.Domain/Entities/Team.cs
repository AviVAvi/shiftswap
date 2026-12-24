namespace ShiftSwap.Domain.Entities;

public class Team
{
    private Team() { }

    public Team(string name, string timeZone)
    {
        Name = name;
        TimeZone = timeZone;
    }

    public int Id { get; private set; }
    public string Name { get; private set; } = "";

    /// <summary>IANA id, e.g. <c>Europe/Stockholm</c>.</summary>
    public string TimeZone { get; private set; } = "";
}
