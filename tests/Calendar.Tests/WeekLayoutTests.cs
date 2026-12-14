using Calendar.Web.Feeds;
using Calendar.Web.Views;

namespace Calendar.Tests;

/// <summary>
/// Lays a week of merged events out for the week grid, in the display time zone (Europe/Lisbon):
/// which day, how far down (minutes from the first hour), how tall, and side by side when they overlap.
/// </summary>
public class WeekLayoutTests
{
    private static readonly TimeZoneInfo Lisbon = TimeZoneInfo.FindSystemTimeZoneById("Europe/Lisbon");

    private static CalendarEvent At(string title, string startUtc, int minutes, string source = "Work")
    {
        var start = DateTimeOffset.Parse(startUtc + "Z");
        return new CalendarEvent(source, title, start, start.AddMinutes(minutes), AllDay: false);
    }

    private static CalendarEvent AllDay(string title, string date, int days = 1)
    {
        var start = new DateTimeOffset(DateOnly.Parse(date).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        return new CalendarEvent("iCloud", title, start, start.AddDays(days), AllDay: true);
    }

    [Theory]
    [InlineData("2026-12-14", "2026-12-14")] // a Monday
    [InlineData("2026-12-17", "2026-12-14")] // a Thursday
    [InlineData("2026-12-20", "2026-12-14")] // a Sunday belongs to the week before
    public void A_week_starts_on_Monday(string day, string monday)
    {
        Assert.Equal(DateOnly.Parse(monday), WeekLayout.MondayOf(DateOnly.Parse(day)));
    }

    [Fact]
    public void A_week_has_seven_days_from_Monday()
    {
        var week = WeekLayout.Build([], new DateOnly(2026, 12, 14), Lisbon);

        Assert.Equal(
            ["2026-12-14", "2026-12-15", "2026-12-16", "2026-12-17", "2026-12-18", "2026-12-19", "2026-12-20"],
            week.Days.Select(d => d.Date.ToString("yyyy-MM-dd")));
    }

    [Fact]
    public void Times_show_in_Lisbon_time_including_summer_time()
    {
        // 13 July: Lisbon is UTC+1.
        var week = WeekLayout.Build([At("Swim", "2026-07-14T09:00:00", 60)], new DateOnly(2026, 7, 13), Lisbon);

        var block = Assert.Single(week.Days[1].Blocks);
        Assert.Equal(new TimeOnly(10, 0), block.Start);
        Assert.Equal(new TimeOnly(11, 0), block.End);
    }

    [Fact]
    public void The_grid_runs_from_8_to_23_and_grows_for_earlier_or_later_events()
    {
        Assert.Equal((8, 23), WeekLayout.Build([], new DateOnly(2026, 12, 14), Lisbon).Hours);

        var early = WeekLayout.Build(
            [At("Flight", "2026-12-15T06:30:00", 60), At("Late call", "2026-12-16T23:00:00", 30)],
            new DateOnly(2026, 12, 14), Lisbon);

        Assert.Equal((6, 24), early.Hours);
    }

    [Fact]
    public void A_block_knows_its_minutes_from_the_first_hour_and_its_length()
    {
        var week = WeekLayout.Build([At("Planning", "2026-12-14T10:00:00", 90)], new DateOnly(2026, 12, 14), Lisbon);

        var block = Assert.Single(week.Days[0].Blocks);
        Assert.Equal(120, block.TopMinutes);    // 10:00 is 2 hours after 08:00
        Assert.Equal(90, block.LengthMinutes);
        Assert.Equal(15 * 60, week.TotalMinutes);
    }

    [Fact]
    public void Overlapping_events_sit_side_by_side()
    {
        var week = WeekLayout.Build(
            [At("A", "2026-12-14T09:00:00", 60), At("B", "2026-12-14T09:30:00", 60), At("C", "2026-12-14T11:00:00", 30)],
            new DateOnly(2026, 12, 14), Lisbon);

        var lanes = week.Days[0].Blocks.ToDictionary(b => b.Event.Title, b => (b.Lane, b.Lanes));
        Assert.Equal((0, 2), lanes["A"]);
        Assert.Equal((1, 2), lanes["B"]);
        Assert.Equal((0, 1), lanes["C"]); // no longer overlapping: full width again
    }

    [Fact]
    public void An_event_past_midnight_shows_on_both_days()
    {
        var week = WeekLayout.Build([At("Party", "2026-12-18T22:00:00", 180)], new DateOnly(2026, 12, 14), Lisbon);

        Assert.Equal((new TimeOnly(22, 0), new TimeOnly(0, 0)), (week.Days[4].Blocks[0].Start, week.Days[4].Blocks[0].End));
        Assert.Equal((new TimeOnly(0, 0), new TimeOnly(1, 0)), (week.Days[5].Blocks[0].Start, week.Days[5].Blocks[0].End));
    }

    [Fact]
    public void All_day_events_go_in_the_all_day_row_of_each_of_their_days()
    {
        var week = WeekLayout.Build([AllDay("Holiday", "2026-12-18", days: 2)], new DateOnly(2026, 12, 14), Lisbon);

        Assert.Equal(
            [0, 0, 0, 0, 1, 1, 0],
            week.Days.Select(d => d.AllDay.Count));
        Assert.All(week.Days, d => Assert.Empty(d.Blocks));
    }

    [Fact]
    public void Events_of_other_weeks_are_left_out()
    {
        var week = WeekLayout.Build(
            [At("Before", "2026-12-13T12:00:00", 60), At("After", "2026-12-21T12:00:00", 60)],
            new DateOnly(2026, 12, 14), Lisbon);

        Assert.All(week.Days, d => Assert.Empty(d.Blocks));
    }
}
