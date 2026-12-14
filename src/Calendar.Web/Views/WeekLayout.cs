using Calendar.Web.Feeds;

namespace Calendar.Web.Views;

/// <summary>A timed event on one day of the grid. End 00:00 means midnight at the end of the day.</summary>
public sealed record EventBlock(
    CalendarEvent Event, TimeOnly Start, TimeOnly End, int TopMinutes, int LengthMinutes, int Lane, int Lanes);

public sealed record DayColumn(DateOnly Date, IReadOnlyList<CalendarEvent> AllDay, IReadOnlyList<EventBlock> Blocks);

/// <summary>Seven days from Monday; the grid shows the hours First to Last.</summary>
public sealed record Week(DateOnly Monday, IReadOnlyList<DayColumn> Days, (int First, int Last) Hours)
{
    public int TotalMinutes => (Hours.Last - Hours.First) * 60;
}

public static class WeekLayout
{
    private const int FirstHour = 8;
    private const int LastHour = 23;

    public static DateOnly MondayOf(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    public static Week Build(IEnumerable<CalendarEvent> events, DateOnly monday, TimeZoneInfo zone)
    {
        var all = events.ToList();
        var dates = Enumerable.Range(0, 7).Select(monday.AddDays).ToList();

        // Each timed event, cut at midnight in the display zone, as (date, start, end) in local minutes of that day.
        var pieces = all.Where(e => !e.AllDay).SelectMany(e => Split(e, zone)).Where(p => dates.Contains(p.Date)).ToList();

        var first = Math.Min(FirstHour, pieces.Count == 0 ? FirstHour : pieces.Min(p => p.From) / 60);
        var last = Math.Max(LastHour, pieces.Count == 0 ? LastHour : (pieces.Max(p => p.To) + 59) / 60);

        var days = dates.Select(date => new DayColumn(
            date,
            all.Where(e => e.AllDay && CoversDate(e, date)).OrderBy(e => e.Source).ThenBy(e => e.Title).ToList(),
            Lay(pieces.Where(p => p.Date == date).ToList(), first))).ToList();

        return new Week(monday, days, (first, last));
    }

    /// <summary>All-day events carry their dates as written (offset 0); the end date is exclusive.</summary>
    private static bool CoversDate(CalendarEvent e, DateOnly date)
    {
        var start = DateOnly.FromDateTime(e.Start.DateTime);
        var end = DateOnly.FromDateTime(e.End.DateTime);
        return date >= start && (date < end || (end <= start && date == start));
    }

    private sealed record Piece(CalendarEvent Event, DateOnly Date, int From, int To);

    private static IEnumerable<Piece> Split(CalendarEvent e, TimeZoneInfo zone)
    {
        var start = TimeZoneInfo.ConvertTime(e.Start, zone).DateTime;
        var end = TimeZoneInfo.ConvertTime(e.End, zone).DateTime;
        if (end <= start) end = start.AddMinutes(15); // zero-length events still get a sliver

        for (var day = start.Date; day < end; day = day.AddDays(1))
        {
            var from = start > day ? start : day;
            var to = end < day.AddDays(1) ? end : day.AddDays(1);
            yield return new Piece(e, DateOnly.FromDateTime(day), (int)(from - day).TotalMinutes, (int)(to - day).TotalMinutes);
        }
    }

    /// <summary>Overlapping events share the width: each group of overlaps gets as many lanes as it needs.</summary>
    private static List<EventBlock> Lay(List<Piece> pieces, int firstHour)
    {
        var blocks = new List<EventBlock>();
        var ordered = pieces.OrderBy(p => p.From).ThenByDescending(p => p.To).ThenBy(p => p.Event.Source).ToList();

        var group = new List<(Piece Piece, int Lane)>();
        var groupEnd = -1;
        foreach (var piece in ordered)
        {
            if (piece.From >= groupEnd && group.Count > 0)
            {
                Flush();
            }
            var lane = 0;
            while (group.Any(g => g.Lane == lane && g.Piece.To > piece.From)) lane++;
            group.Add((piece, lane));
            groupEnd = Math.Max(groupEnd, piece.To);
        }
        Flush();
        return blocks;

        void Flush()
        {
            var lanes = group.Count == 0 ? 0 : group.Max(g => g.Lane) + 1;
            blocks.AddRange(group.Select(g => new EventBlock(
                g.Piece.Event,
                TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(g.Piece.From % (24 * 60))),
                TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(g.Piece.To % (24 * 60))),
                g.Piece.From - firstHour * 60,
                g.Piece.To - g.Piece.From,
                g.Lane,
                lanes)));
            group.Clear();
            groupEnd = -1;
        }
    }
}
