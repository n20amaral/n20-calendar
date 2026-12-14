using Calendar.Web.Feeds;

namespace Calendar.Web.Views;

/// <summary>Busy from minute <see cref="From"/> to minute <see cref="To"/> of a day (0–1440, 1440 = midnight at its end).</summary>
public sealed record BusySpan(int From, int To);

/// <summary>One day of the public view: whether it is busy all day, and its busy spans.</summary>
public sealed record BusyDay(DateOnly Date, bool AllDay, IReadOnlyList<BusySpan> Spans);

/// <summary>
/// Every calendar's busy time merged per day in the display zone. Overlapping and touching events become
/// one span, so a span tells neither how many events it holds nor which calendars they came from.
/// </summary>
public static class BusyTimeline
{
    private const int MinutesPerDay = 24 * 60;
    private const int ShortestMinutes = 15;

    public static IReadOnlyList<BusyDay> Build(IEnumerable<CalendarEvent> events, DateOnly first, int days, TimeZoneInfo zone)
    {
        var busy = events.Where(e => e.Busy).ToList();
        var dates = Enumerable.Range(0, days).Select(first.AddDays).ToList();

        var pieces = busy.Where(e => !e.AllDay).SelectMany(e => Split(e, zone)).ToLookup(p => p.Date, p => p.Span);
        var allDay = busy.Where(e => e.AllDay).ToList();

        return dates.Select(date => new BusyDay(
            date,
            allDay.Any(e => Covers(e, date)),
            Merge(pieces[date]))).ToList();
    }

    /// <summary>All-day events carry their dates as written (offset 0); the end date is exclusive.</summary>
    private static bool Covers(CalendarEvent e, DateOnly date)
    {
        var start = DateOnly.FromDateTime(e.Start.DateTime);
        var end = DateOnly.FromDateTime(e.End.DateTime);
        return date >= start && (date < end || (end <= start && date == start));
    }

    private static IEnumerable<(DateOnly Date, BusySpan Span)> Split(CalendarEvent e, TimeZoneInfo zone)
    {
        var start = TimeZoneInfo.ConvertTime(e.Start, zone).DateTime;
        var end = TimeZoneInfo.ConvertTime(e.End, zone).DateTime;
        if (end <= start) end = start.AddMinutes(ShortestMinutes); // zero-length events still get a sliver

        for (var day = start.Date; day < end; day = day.AddDays(1))
        {
            var from = start > day ? start : day;
            var to = end < day.AddDays(1) ? end : day.AddDays(1);
            yield return (DateOnly.FromDateTime(day), new BusySpan((int)(from - day).TotalMinutes, (int)(to - day).TotalMinutes));
        }
    }

    private static List<BusySpan> Merge(IEnumerable<BusySpan> spans)
    {
        var merged = new List<BusySpan>();
        foreach (var span in spans.OrderBy(s => s.From))
        {
            if (merged.Count > 0 && span.From <= merged[^1].To)
                merged[^1] = merged[^1] with { To = Math.Max(merged[^1].To, span.To) };
            else
                merged.Add(span);
        }
        return merged;
    }
}
