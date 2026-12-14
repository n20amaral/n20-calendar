using System.Globalization;
using Calendar.Web.Feeds;

namespace Calendar.Web.Views;

/// <summary>
/// Design C "day strips", the public page: two weeks from a Monday, one bar per day with the busy spans.
/// Built from busy times only: no titles, calendar names or colours exist here.
/// </summary>
public sealed class Availability
{
    public const int Days = 14;
    private const int FirstHour = 8;
    private const int LastHour = 23;
    private static readonly CultureInfo En = CultureInfo.InvariantCulture;

    public Availability(FeedCache cache, CalendarOptions options, TimeProvider time, string? from)
    {
        Zone = TimeZoneInfo.FindSystemTimeZoneById(options.TimeZone);
        Now = TimeZoneInfo.ConvertTime(time.GetUtcNow(), Zone);
        Today = DateOnly.FromDateTime(Now.DateTime);
        var day = DateOnly.TryParseExact(from, "yyyy-MM-dd", En, DateTimeStyles.None, out var asked) ? asked : Today;
        Monday = WeekLayout.MondayOf(day);
        Title = options.PublicTitle;
        Rows = BusyTimeline.Build(cache.Events(), Monday, Days, Zone);
        // Only when the last fetch was: which calendars there are, and how they are doing, stays private.
        LastSync = cache.Sources().Max(s => s.LastSuccess);

        var spans = Rows.SelectMany(r => r.Spans).ToList();
        First = Math.Min(FirstHour, spans.Count == 0 ? FirstHour : spans.Min(s => s.From) / 60);
        Last = Math.Max(LastHour, spans.Count == 0 ? LastHour : (spans.Max(s => s.To) + 59) / 60);
    }

    public string Title { get; }
    public TimeZoneInfo Zone { get; }
    public DateTimeOffset Now { get; }
    public DateOnly Today { get; }
    public DateOnly Monday { get; }
    public IReadOnlyList<BusyDay> Rows { get; }
    public DateTimeOffset? LastSync { get; }

    /// <summary>The strips run from hour First to hour Last, wider only when a busy span falls outside 08–23.</summary>
    public int First { get; }
    public int Last { get; }

    public string Href(DateOnly monday) => $"/?from={monday:yyyy-MM-dd}";

    public MonthGrid Month => new(Monday, Today, Monday, Monday.AddDays(Days), Href);

    public bool ShowsToday => Today >= Monday && Today < Monday.AddDays(Days);

    /// <summary>"14 – 27 Dec 2026", "28 Dec 2026 – 10 Jan 2027".</summary>
    public string Range
    {
        get
        {
            var end = Monday.AddDays(Days - 1);
            if (Monday.Month == end.Month)
                return $"{Monday.Day} – {end.ToString("d MMM yyyy", En)}";
            if (Monday.Year == end.Year)
                return $"{Monday.ToString("d MMM", En)} – {end.ToString("d MMM yyyy", En)}";
            return $"{Monday.ToString("d MMM yyyy", En)} – {end.ToString("d MMM yyyy", En)}";
        }
    }

    /// <summary>"Lisbon" from "Europe/Lisbon"; Windows names stay whole.</summary>
    public string Place => Zone.Id.Contains('/') ? Zone.Id[(Zone.Id.LastIndexOf('/') + 1)..].Replace('_', ' ') : Zone.Id;

    public string DayLabel(DateOnly date) => date.ToString("ddd d", En);

    public IEnumerable<int> HourMarks => Enumerable.Range(First, Last - First).Where(h => h % 2 == 0);

    public string Clock(DateTimeOffset at)
    {
        var local = TimeZoneInfo.ConvertTime(at, Zone);
        return DateOnly.FromDateTime(local.DateTime) == Today
            ? local.ToString("HH:mm", En)
            : local.ToString("d MMM HH:mm", En);
    }

    private int Total => (Last - First) * 60;

    private string Pct(double minutes) => (Math.Clamp(minutes, 0, Total) / Total * 100).ToString("0.##", En) + "%";

    public string Left(int minutes) => Pct(minutes - First * 60);

    public string Width(BusySpan s) => Pct(Math.Max(s.To - s.From, 15));

    public string NowLeft => Left((int)Now.DateTime.TimeOfDay.TotalMinutes);

    public string GridStep => (100.0 / (Last - First) * 2).ToString("0.##", En) + "%";

    public static string Times(BusySpan s) => $"{Hm(s.From)}–{Hm(s.To)}";

    private static string Hm(int minutes) => $"{minutes / 60 % 24:00}:{minutes % 60:00}";
}
