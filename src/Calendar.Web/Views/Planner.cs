using System.Globalization;
using Calendar.Web.Feeds;

namespace Calendar.Web.Views;

/// <summary>Everything one planner page shows, worked out once per request.</summary>
public sealed class Planner
{
    private static readonly CultureInfo En = CultureInfo.InvariantCulture;

    public Planner(FeedCache cache, CalendarOptions options, TimeProvider time, string? week, string path)
    {
        Zone = TimeZoneInfo.FindSystemTimeZoneById(options.TimeZone);
        Now = TimeZoneInfo.ConvertTime(time.GetUtcNow(), Zone);
        Today = DateOnly.FromDateTime(Now.DateTime);
        Path = path;
        var day = DateOnly.TryParseExact(week, "yyyy-MM-dd", En, DateTimeStyles.None, out var asked) ? asked : Today;
        Week = WeekLayout.Build(cache.Events(), WeekLayout.MondayOf(day), Zone);
        Sources = cache.Sources();
    }

    public TimeZoneInfo Zone { get; }
    public DateTimeOffset Now { get; }
    public DateOnly Today { get; }
    public Week Week { get; }
    public IReadOnlyList<FeedSource> Sources { get; }

    /// <summary>"/" for the week grid, "/agenda" for the list.</summary>
    public string Path { get; }

    public DateOnly Monday => Week.Monday;
    public bool IsThisWeek => Today >= Monday && Today < Monday.AddDays(7);

    public string WeekHref(DateOnly monday) => $"{Path}?week={monday:yyyy-MM-dd}";

    /// <summary>"14 – 20 Dec 2026", "28 Dec – 3 Jan 2027".</summary>
    public string Range
    {
        get
        {
            var sunday = Monday.AddDays(6);
            if (Monday.Month == sunday.Month)
                return $"{Monday.Day} – {sunday.ToString("d MMM yyyy", En)}";
            if (Monday.Year == sunday.Year)
                return $"{Monday.ToString("d MMM", En)} – {sunday.ToString("d MMM yyyy", En)}";
            return $"{Monday.ToString("d MMM yyyy", En)} – {sunday.ToString("d MMM yyyy", En)}";
        }
    }

    public string DayLabel(DateOnly date) => date.ToString("ddd d", En);

    public string Clock(DateTimeOffset at)
    {
        var local = TimeZoneInfo.ConvertTime(at, Zone);
        return DateOnly.FromDateTime(local.DateTime) == Today
            ? local.ToString("HH:mm", En)
            : local.ToString("d MMM HH:mm", En);
    }

    public DateTimeOffset? LastSync => Sources.Max(s => s.LastSuccess);

    public bool AllOk => Sources.All(s => s.Error is null && s.LastSuccess is not null);

    /// <summary>Minutes since the first hour of the grid, as a CSS percentage of its height.</summary>
    public string Pct(double minutes) => (minutes / Week.TotalMinutes * 100).ToString("0.##", En) + "%";

    public string NowPct =>
        Pct(Now.DateTime.TimeOfDay.TotalMinutes - Week.Hours.First * 60);

    public static string Times(TimeOnly start, TimeOnly end) => $"{start:HH\\:mm}–{end:HH\\:mm}";

    public string Times(CalendarEvent e) => e.AllDay
        ? "all day"
        : Times(TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(e.Start, Zone).DateTime),
                TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(e.End, Zone).DateTime));

    public string ColorOf(string source) => Sources.FirstOrDefault(s => s.Name == source)?.Color ?? "#57606a";

    public string BlockStyle(EventBlock b) =>
        $"--c:{ColorOf(b.Event.Source)};top:{Pct(b.TopMinutes)};height:{Pct(Math.Max(b.LengthMinutes, 15))};"
        + $"left:{(100.0 * b.Lane / b.Lanes).ToString("0.##", En)}%;width:{(100.0 / b.Lanes).ToString("0.##", En)}%";

    /// <summary>The events of one day for the agenda: all-day first, then by start.</summary>
    public IEnumerable<CalendarEvent> AgendaOf(DayColumn day) =>
        day.AllDay.Concat(day.Blocks.Select(b => b.Event).Distinct());

    /// <summary>The weeks (Monday first) of the month that holds this week's Monday; null = another month.</summary>
    public IReadOnlyList<DateOnly?[]> MonthWeeks
    {
        get
        {
            var first = new DateOnly(Monday.Year, Monday.Month, 1);
            var rows = new List<DateOnly?[]>();
            for (var monday = WeekLayout.MondayOf(first); monday.Month == first.Month || monday < first; monday = monday.AddDays(7))
                rows.Add(Enumerable.Range(0, 7).Select(i => monday.AddDays(i))
                    .Select(d => d.Month == first.Month ? d : (DateOnly?)null).ToArray());
            return rows;
        }
    }

    public string MonthTitle => new DateOnly(Monday.Year, Monday.Month, 1).ToString("MMMM yyyy", En);
}
