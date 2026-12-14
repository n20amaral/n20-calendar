using Calendar.Web.Feeds;
using Calendar.Web.Views;

namespace Calendar.Tests;

/// <summary>
/// The public view: every calendar's busy time merged into one set of spans per day, in the display zone,
/// so nothing tells which calendar or how many events a span holds.
/// </summary>
public class BusyTimelineTests
{
    private static readonly TimeZoneInfo Lisbon = TimeZoneInfo.FindSystemTimeZoneById("Europe/Lisbon");
    private static readonly DateOnly Monday = new(2026, 12, 14);

    private static CalendarEvent Timed(string source, int day, int hour, int minute, int minutes, bool busy = true)
    {
        var start = new DateTimeOffset(2026, 12, day, hour, minute, 0, TimeSpan.Zero);
        return new CalendarEvent(source, "secret", start, start.AddMinutes(minutes), AllDay: false, Busy: busy);
    }

    private static CalendarEvent AllDay(int day, int days = 1, bool busy = true)
    {
        var start = new DateTimeOffset(2026, 12, day, 0, 0, 0, TimeSpan.Zero);
        return new CalendarEvent("iCloud", "secret", start, start.AddDays(days), AllDay: true, Busy: busy);
    }

    private static BusyDay Day(IReadOnlyList<BusyDay> days, int day) => days.Single(d => d.Date.Day == day);

    [Fact]
    public void It_covers_the_asked_days_in_order()
    {
        var days = BusyTimeline.Build([], Monday, 14, Lisbon);

        Assert.Equal(Enumerable.Range(0, 14).Select(Monday.AddDays), days.Select(d => d.Date));
        Assert.All(days, d => { Assert.Empty(d.Spans); Assert.False(d.AllDay); });
    }

    [Fact]
    public void Overlapping_and_touching_events_from_different_calendars_become_one_span()
    {
        var days = BusyTimeline.Build(
            [Timed("Work", 14, 10, 0, 60), Timed("Outlook", 14, 10, 30, 60), Timed("iCloud", 14, 11, 30, 30), Timed("Work", 14, 13, 0, 30)],
            Monday, 7, Lisbon);

        Assert.Equal([new BusySpan(600, 720), new BusySpan(780, 810)], Day(days, 14).Spans);
    }

    [Fact]
    public void Spans_are_in_the_display_zone()
    {
        var madrid = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid"); // UTC+1 in December

        var days = BusyTimeline.Build([Timed("Work", 14, 9, 0, 30)], Monday, 7, madrid);

        Assert.Equal([new BusySpan(600, 630)], Day(days, 14).Spans);
    }

    [Fact]
    public void An_event_past_midnight_is_split_over_both_days()
    {
        var days = BusyTimeline.Build([Timed("Outlook", 14, 22, 0, 180)], Monday, 7, Lisbon);

        Assert.Equal([new BusySpan(1320, 1440)], Day(days, 14).Spans);
        Assert.Equal([new BusySpan(0, 60)], Day(days, 15).Spans);
    }

    [Fact]
    public void Free_events_are_left_out()
    {
        var days = BusyTimeline.Build([Timed("Work", 14, 9, 0, 60, busy: false), AllDay(15, busy: false)], Monday, 7, Lisbon);

        Assert.Empty(Day(days, 14).Spans);
        Assert.False(Day(days, 15).AllDay);
    }

    [Fact]
    public void A_busy_all_day_event_marks_each_of_its_days()
    {
        var days = BusyTimeline.Build([AllDay(19, days: 2)], Monday, 7, Lisbon);

        Assert.Equal([19, 20], days.Where(d => d.AllDay).Select(d => d.Date.Day));
    }

    [Fact]
    public void A_zero_length_event_still_shows_as_15_minutes()
    {
        var days = BusyTimeline.Build([Timed("Work", 14, 9, 0, 0)], Monday, 7, Lisbon);

        Assert.Equal([new BusySpan(540, 555)], Day(days, 14).Spans);
    }
}
