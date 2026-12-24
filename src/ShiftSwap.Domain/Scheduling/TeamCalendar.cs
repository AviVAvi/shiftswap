using System.Globalization;

namespace ShiftSwap.Domain.Scheduling;

/// <summary>Turns UTC instants into the team's local days and weeks, and back. All clock-change handling is here.</summary>
public sealed class TeamCalendar(TimeZoneInfo zone)
{
    public static TeamCalendar For(string timeZoneId) => new(TimeZoneInfo.FindSystemTimeZoneById(timeZoneId));

    public DateTime ToLocal(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, zone).DateTime;

    public DateOnly LocalDate(DateTimeOffset instant) => DateOnly.FromDateTime(ToLocal(instant));

    /// <summary>
    /// A local wall-clock time as a UTC instant. A time skipped when clocks go forward moves on by the
    /// skipped amount; a time that happens twice resolves to the standard-time (second) one.
    /// </summary>
    public DateTimeOffset ToUtc(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(local))
        {
            var before = zone.GetUtcOffset(local.AddHours(-3));
            return new DateTimeOffset(local, before).ToUniversalTime();
        }
        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }

    public DateTimeOffset StartOfDay(DateOnly date) => ToUtc(date, TimeOnly.MinValue);

    /// <summary>Monday of the week the date is in.</summary>
    public static DateOnly WeekStart(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    public string Describe(DateTimeOffset start, DateTimeOffset end)
    {
        var from = ToLocal(start);
        return string.Create(CultureInfo.InvariantCulture, $"{from:ddd d MMM HH:mm}–{ToLocal(end):HH:mm}");
    }

    public static string Describe(DateOnly from, DateOnly to) => from == to
        ? from.ToString("d MMM yyyy", CultureInfo.InvariantCulture)
        : string.Create(CultureInfo.InvariantCulture, $"{from:d MMM}–{to:d MMM yyyy}");
}
