using Ical.Net.DataTypes;
// Ical.Net's event type; ours (CalendarEvent) keeps only what the page shows.
using CalendarEvent_ = Ical.Net.CalendarComponents.CalendarEvent;

namespace Calendar.Web.Feeds;

/// <summary>
/// Reads an ICS feed (Outlook.com, Microsoft 365, iCloud) with Ical.Net, which expands recurrences
/// and resolves both IANA and Windows time zone names.
/// </summary>
public static class IcsParser
{
    /// <summary>The title shown for events published without one (busy-only feeds).</summary>
    public const string UntitledTitle = "Busy";

    /// <summary>
    /// The events of <paramref name="source"/> that overlap [<paramref name="from"/>, <paramref name="to"/>),
    /// in start order, with every occurrence of a recurring event and without cancelled ones.
    /// </summary>
    public static IReadOnlyList<CalendarEvent> Parse(string ics, string source, DateTimeOffset from, DateTimeOffset to)
    {
        var calendar = Load(ics);
        // Start early enough to catch long events that began before the window and still run in it.
        var searchFrom = new CalDateTime(from.UtcDateTime.AddDays(-31), CalDateTime.UtcTzId);

        return calendar.GetOccurrences<CalendarEvent_>(searchFrom)
            .TakeWhile(o => o.Period.StartTime.AsUtc < to.UtcDateTime)
            .Select(o => ToEvent(o, source))
            .Where(e => e is not null && e.End > from && e.Start < to)
            .Select(e => e!)
            .OrderBy(e => e.Start)
            .ToList();
    }

    private static Ical.Net.Calendar Load(string ics)
    {
        try
        {
            return Ical.Net.Calendar.Load(ics) ?? throw new FeedFormatException("The feed is not a calendar.");
        }
        catch (FeedFormatException) { throw; }
        catch (Exception e)
        {
            throw new FeedFormatException("The feed is not a valid calendar.", e);
        }
    }

    private static CalendarEvent? ToEvent(Occurrence occurrence, string source)
    {
        var ev = (CalendarEvent_)occurrence.Source;
        if (string.Equals(ev.Status, "CANCELLED", StringComparison.OrdinalIgnoreCase))
            return null;

        var start = occurrence.Period.StartTime;
        var end = occurrence.Period.EffectiveEndTime ?? start;
        var allDay = !start.HasTime;
        var title = string.IsNullOrWhiteSpace(ev.Summary) ? UntitledTitle : ev.Summary.Trim();

        return new CalendarEvent(source, title, ToOffset(start), ToOffset(end), allDay, IsBusy(ev));
    }

    /// <summary>
    /// Free time is TRANSP:TRANSPARENT (iCloud, RFC 5545) or X-MICROSOFT-CDO-BUSYSTATUS:FREE (Outlook, Microsoft 365,
    /// which mark birthdays and holidays that way). Anything else, tentative and out of office included, is busy.
    /// </summary>
    private static bool IsBusy(CalendarEvent_ ev) =>
        !string.Equals(ev.Properties.Get<string>("TRANSP")?.Trim(), "TRANSPARENT", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(ev.Properties.Get<string>("X-MICROSOFT-CDO-BUSYSTATUS")?.Trim(), "FREE", StringComparison.OrdinalIgnoreCase);

    /// <summary>All-day dates and floating times have no zone: they are kept as written, at offset 0.</summary>
    private static DateTimeOffset ToOffset(CalDateTime value) =>
        value.HasTime && !value.IsFloating
            ? new DateTimeOffset(value.AsUtc, TimeSpan.Zero)
            : new DateTimeOffset(DateTime.SpecifyKind(value.Value, DateTimeKind.Unspecified), TimeSpan.Zero);
}

public sealed class FeedFormatException(string message, Exception? inner = null) : Exception(message, inner);
