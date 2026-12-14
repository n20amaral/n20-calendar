using Calendar.Web.Feeds;

namespace Calendar.Tests;

/// <summary>
/// Turns an ICS feed into the events of a time window. Only the time and the title survive:
/// location, description, attendees and links never leave the parser.
/// </summary>
public class IcsParserTests
{
    private static readonly DateTimeOffset From = new(2026, 12, 14, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset To = From.AddDays(7);

    private static string Feed(params string[] events) =>
        "BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//test//EN\r\n" + string.Join("\r\n", events) + "\r\nEND:VCALENDAR\r\n";

    [Fact]
    public void A_single_event_keeps_its_title_and_UTC_times()
    {
        var ics = Feed("""
            BEGIN:VEVENT
            UID:1
            DTSTART:20261214T090000Z
            DTEND:20261214T093000Z
            SUMMARY:Daily standup
            LOCATION:Room 4
            DESCRIPTION:Join at https://teams.example/secret
            END:VEVENT
            """);

        var e = Assert.Single(IcsParser.Parse(ics, "Work", From, To));

        Assert.Equal("Work", e.Source);
        Assert.Equal("Daily standup", e.Title);
        Assert.Equal(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero), e.Start);
        Assert.Equal(new DateTimeOffset(2026, 12, 14, 9, 30, 0, TimeSpan.Zero), e.End);
        Assert.False(e.AllDay);
    }

    [Fact]
    public void An_event_keeps_nothing_but_source_title_times_all_day_and_busy()
    {
        Assert.Equal(
            ["AllDay", "Busy", "End", "Source", "Start", "Title"],
            typeof(CalendarEvent).GetProperties().Select(p => p.Name).Order());
    }

    [Theory]
    [InlineData("Europe/Lisbon", 9)]          // IANA (iCloud), UTC+0 in December
    [InlineData("GMT Standard Time", 9)]      // Windows (Outlook, Microsoft 365)
    [InlineData("Europe/Berlin", 8)]          // UTC+1 in December
    public void Local_times_with_a_time_zone_become_UTC(string tzid, int utcHour)
    {
        var ics = Feed($"""
            BEGIN:VEVENT
            UID:1
            DTSTART;TZID={tzid}:20261215T090000
            DTEND;TZID={tzid}:20261215T100000
            SUMMARY:Planning
            END:VEVENT
            """);

        var e = Assert.Single(IcsParser.Parse(ics, "Work", From, To));

        Assert.Equal(new DateTimeOffset(2026, 12, 15, utcHour, 0, 0, TimeSpan.Zero), e.Start);
    }

    [Fact]
    public void An_all_day_event_is_marked_all_day()
    {
        var ics = Feed("""
            BEGIN:VEVENT
            UID:1
            DTSTART;VALUE=DATE:20261219
            DTEND;VALUE=DATE:20261220
            SUMMARY:Christmas market
            END:VEVENT
            """);

        var e = Assert.Single(IcsParser.Parse(ics, "iCloud", From, To));

        Assert.True(e.AllDay);
        Assert.Equal("Christmas market", e.Title);
        Assert.Equal(new DateOnly(2026, 12, 19), DateOnly.FromDateTime(e.Start.DateTime));
    }

    [Fact]
    public void A_recurring_event_appears_once_per_occurrence_in_the_window_without_cancelled_ones()
    {
        var ics = Feed("""
            BEGIN:VEVENT
            UID:standup
            DTSTART:20261201T090000Z
            DTEND:20261201T093000Z
            RRULE:FREQ=DAILY;BYDAY=MO,TU,WE,TH,FR
            EXDATE:20261216T090000Z
            SUMMARY:Daily standup
            END:VEVENT
            """);

        var starts = IcsParser.Parse(ics, "Work", From, To).Select(e => e.Start.Day).ToList();

        Assert.Equal([14, 15, 17, 18], starts);
    }

    [Fact]
    public void A_moved_occurrence_shows_at_its_new_time_only()
    {
        var ics = Feed("""
            BEGIN:VEVENT
            UID:standup
            DTSTART:20261214T090000Z
            DTEND:20261214T093000Z
            RRULE:FREQ=DAILY;COUNT=3
            SUMMARY:Daily standup
            END:VEVENT
            """, """
            BEGIN:VEVENT
            UID:standup
            RECURRENCE-ID:20261215T090000Z
            DTSTART:20261215T110000Z
            DTEND:20261215T113000Z
            SUMMARY:Daily standup (moved)
            END:VEVENT
            """);

        var events = IcsParser.Parse(ics, "Work", From, To).Select(e => (e.Start.Day, e.Start.Hour, e.Title)).ToList();

        Assert.Equal([(14, 9, "Daily standup"), (15, 11, "Daily standup (moved)"), (16, 9, "Daily standup")], events);
    }

    [Fact]
    public void Events_outside_the_window_are_left_out_and_the_rest_come_in_start_order()
    {
        var ics = Feed("""
            BEGIN:VEVENT
            UID:b
            DTSTART:20261216T120000Z
            DTEND:20261216T130000Z
            SUMMARY:Later
            END:VEVENT
            """, """
            BEGIN:VEVENT
            UID:a
            DTSTART:20261214T080000Z
            DTEND:20261214T083000Z
            SUMMARY:Earlier
            END:VEVENT
            """, """
            BEGIN:VEVENT
            UID:old
            DTSTART:20261101T080000Z
            DTEND:20261101T083000Z
            SUMMARY:Last month
            END:VEVENT
            """);

        Assert.Equal(["Earlier", "Later"], IcsParser.Parse(ics, "Outlook", From, To).Select(e => e.Title));
    }

    [Fact]
    public void Cancelled_events_are_left_out()
    {
        var ics = Feed("""
            BEGIN:VEVENT
            UID:1
            DTSTART:20261214T090000Z
            DTEND:20261214T100000Z
            STATUS:CANCELLED
            SUMMARY:Canceled: Review
            END:VEVENT
            """);

        Assert.Empty(IcsParser.Parse(ics, "Work", From, To));
    }

    [Fact]
    public void An_event_without_a_title_shows_as_Busy()
    {
        // Busy-only publishing (Microsoft 365 "Can view when I'm busy") leaves titles out.
        var ics = Feed("""
            BEGIN:VEVENT
            UID:1
            DTSTART:20261214T090000Z
            DTEND:20261214T100000Z
            END:VEVENT
            """);

        Assert.Equal("Busy", Assert.Single(IcsParser.Parse(ics, "Work", From, To)).Title);
    }

    [Fact]
    public void An_event_is_busy_unless_the_feed_marks_it_free()
    {
        var ics = Feed("""
            BEGIN:VEVENT
            UID:1
            DTSTART:20261214T090000Z
            DTEND:20261214T100000Z
            SUMMARY:Meeting
            END:VEVENT
            """, """
            BEGIN:VEVENT
            UID:2
            DTSTART:20261215T090000Z
            DTEND:20261215T100000Z
            SUMMARY:Reminder
            TRANSP:TRANSPARENT
            END:VEVENT
            """, """
            BEGIN:VEVENT
            UID:3
            DTSTART;VALUE=DATE:20261216
            DTEND;VALUE=DATE:20261217
            SUMMARY:Birthday
            X-MICROSOFT-CDO-BUSYSTATUS:FREE
            END:VEVENT
            """, """
            BEGIN:VEVENT
            UID:4
            DTSTART:20261217T090000Z
            DTEND:20261217T100000Z
            SUMMARY:Out of office
            TRANSP:OPAQUE
            X-MICROSOFT-CDO-BUSYSTATUS:OOF
            END:VEVENT
            """);

        var busy = IcsParser.Parse(ics, "Work", From, To).ToDictionary(e => e.Title, e => e.Busy);

        Assert.True(busy["Meeting"]);
        Assert.False(busy["Reminder"]);
        Assert.False(busy["Birthday"]);
        Assert.True(busy["Out of office"]);
    }

    [Fact]
    public void A_broken_feed_throws_a_FeedFormatException()
    {
        Assert.Throws<FeedFormatException>(() => IcsParser.Parse("<html>Sign in</html>", "Work", From, To));
    }
}
