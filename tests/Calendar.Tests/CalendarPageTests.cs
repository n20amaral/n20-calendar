using System.Net;
using Calendar.Web.Feeds;
using Microsoft.Extensions.DependencyInjection;

namespace Calendar.Tests;

/// <summary>
/// Design C "Planner": the merged week as a grid on desktop (agenda list on phones), with a sidebar that
/// has a month, the calendars and their sync state. "Now" is Monday 14 December 2026, 15:30 in Lisbon.
/// </summary>
public class CalendarPageTests : IAsyncLifetime
{
    private const string WorkUrl = "https://feeds.test/work.ics";
    private const string ICloudUrl = "https://feeds.test/icloud.ics";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly CalendarFactory _factory = new()
    {
        Settings =
        {
            ["Calendar:Feeds:0:Name"] = "Work",
            ["Calendar:Feeds:0:Color"] = "#2f7d5b",
            ["Calendar:Feeds:0:Url"] = WorkUrl,
            ["Calendar:Feeds:1:Name"] = "iCloud",
            ["Calendar:Feeds:1:Color"] = "#c2410c",
            ["Calendar:Feeds:1:Url"] = ICloudUrl,
        },
    };

    private static DateTimeOffset Utc(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, TimeSpan.Zero);

    public ValueTask InitializeAsync()
    {
        _factory.Feeds.Serve(WorkUrl, FakeFeeds.Ics(
            ("Daily standup", Utc(14, 9), 30),
            ("Sprint planning", Utc(14, 10), 90),
            ("Christmas party", Utc(22, 9), 60)));
        _factory.Feeds.Serve(ICloudUrl, FakeFeeds.Ics(("Gym", Utc(17, 19), 60)));
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private async Task<string> Page(string path)
    {
        var client = _factory.CreateSignedInClient();
        await _factory.Services.GetRequiredService<FeedCache>().FirstRefresh.WaitAsync(Ct);
        var response = await client.GetAsync(path, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync(Ct);
    }

    [Fact]
    public async Task The_home_page_shows_this_week_with_every_calendars_events()
    {
        var html = await Page("/");

        Assert.Contains("14 – 20 Dec 2026", html);
        Assert.Contains("<b>Daily standup</b>", html);
        Assert.Contains("<b>Sprint planning</b>", html);
        Assert.Contains("<b>Gym</b>", html);
        Assert.DoesNotContain("Christmas party", html);
    }

    [Fact]
    public async Task Each_event_shows_its_Lisbon_times_and_its_calendars_colour()
    {
        var html = await Page("/");

        Assert.Contains("10:00–11:30", html);
        Assert.Contains("--c:#2f7d5b", html);
        Assert.Contains("--c:#c2410c", html);
    }

    [Fact]
    public async Task Prev_and_next_go_a_week_back_and_forward()
    {
        var html = await Page("/");

        Assert.Contains("href=\"/?week=2026-12-07\"", html);
        Assert.Contains("href=\"/?week=2026-12-21\"", html);
    }

    [Fact]
    public async Task Another_week_shows_its_own_events_and_no_today_marks()
    {
        var html = await Page("/?week=2026-12-21");

        Assert.Contains("21 – 27 Dec 2026", html);
        Assert.Contains("<b>Christmas party</b>", html);
        Assert.DoesNotContain("Daily standup", html);
        Assert.DoesNotContain("class=\"now\"", html);
    }

    [Fact]
    public async Task Today_is_marked_and_the_now_line_sits_at_the_current_time()
    {
        var html = await Page("/");

        Assert.Contains("class=\"gh today\"", html);
        // 15:30 is 450 of the 900 minutes from 08:00 to 23:00.
        Assert.Contains("class=\"now\" style=\"top:50%\"", html);
    }

    [Theory]
    [InlineData("/?week=garbage")]
    [InlineData("/?week=2026-13-45")]
    public async Task A_bad_week_falls_back_to_this_week(string path)
    {
        Assert.Contains("14 – 20 Dec 2026", await Page(path));
    }

    [Fact]
    public async Task The_sidebar_lists_the_calendars_with_their_colours_and_the_last_sync()
    {
        var html = await Page("/");

        Assert.Contains("<i style=\"background:#2f7d5b\"></i>Work", html);
        Assert.Contains("<i style=\"background:#c2410c\"></i>iCloud", html);
        Assert.Contains("Last sync 15:30", html);
        Assert.Contains("All calendars OK", html);
    }

    [Fact]
    public async Task A_failing_calendar_says_since_when_its_events_are_stale()
    {
        await Page("/");
        _factory.Feeds.Fail(ICloudUrl);
        _factory.Time.Advance(TimeSpan.FromMinutes(20)); // also wakes the 15-minute background refresh
        await _factory.Services.GetRequiredService<FeedRefresher>().RefreshAllAsync(Ct);

        var html = await Page("/");

        Assert.Contains("<small class=\"stale\">stale since 15:30</small>", html);
        Assert.Contains("<b>Gym</b>", html);
        Assert.DoesNotContain("All calendars OK", html);
    }

    [Fact]
    public async Task The_mini_month_highlights_the_week_and_links_each_week()
    {
        var html = await Page("/");

        Assert.Contains("December 2026", html);
        Assert.Contains("<a class=\"td\" href=\"/?week=2026-12-14\">14</a>", html);
        Assert.Contains("<a class=\"wk\" href=\"/?week=2026-12-14\">15</a>", html);
        Assert.Contains("<a href=\"/?week=2026-12-28\">31</a>", html);
    }

    [Fact]
    public async Task The_agenda_lists_each_day_with_its_events()
    {
        var html = await Page("/agenda");

        Assert.Contains("<h3>Mon 14 · today</h3>", html);
        Assert.Contains("<time>09:00–09:30</time>", html);
        Assert.Contains("<h3>Thu 17</h3>", html);
        Assert.Contains("href=\"/agenda?week=2026-12-21\"", html);
    }

    [Fact]
    public async Task Titles_from_a_feed_are_text_not_markup()
    {
        _factory.Feeds.Serve(WorkUrl, FakeFeeds.Ics(("<img src=x onerror=alert(1)>", Utc(15, 9), 30)));

        var html = await Page("/");

        Assert.DoesNotContain("<img src=x", html);
        Assert.Contains("&lt;img src=x onerror=alert(1)&gt;", html);
    }

    [Fact]
    public async Task The_page_reloads_itself_every_5_minutes_without_Blazor()
    {
        var html = await Page("/");

        Assert.Contains("<meta http-equiv=\"refresh\" content=\"300\"", html);
        Assert.DoesNotContain("blazor", html, StringComparison.OrdinalIgnoreCase);
        // The one script is the phone swipe (SwipeTests); nothing else.
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(html, "<script"));
    }

    [Fact]
    public async Task No_class_name_looks_like_an_ad_to_ad_blockers()
    {
        // uBlock/AdBlock hide elements by generic class names: a hidden "ad-label" cell shifted the
        // whole week grid by one column (v0.1.0, Nuno's desktop).
        var html = await Page("/");

        var classes = System.Text.RegularExpressions.Regex.Matches(html, "class=\"([^\"]*)\"")
            .SelectMany(m => m.Groups[1].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .ToHashSet();
        Assert.DoesNotContain(classes, c =>
            c is "ad" or "ads" or "advert" or "banner" or "sponsor" or "sponsored"
            || c.StartsWith("ad-", StringComparison.Ordinal) || c.StartsWith("ads-", StringComparison.Ordinal)
            || c.EndsWith("-ad", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Every_week_grid_cell_says_which_row_and_column_it_goes_in()
    {
        // So a cell that is hidden (by an extension, say) leaves a gap instead of shifting the others.
        var html = await Page("/");
        var grid = html[html.IndexOf("<div class=\"week\"", StringComparison.Ordinal)..];

        Assert.Contains("<div class=\"hours\" style=\"grid-area:3/1\">", grid);
        Assert.Contains("<div class=\"allday-label\" style=\"grid-area:2/1\">all day</div>", grid);
        Assert.Contains("<div class=\"col today\" style=\"grid-area:3/2\">", grid);
        Assert.Contains("<div class=\"allday\" style=\"grid-area:2/8\">", grid);
        Assert.Contains("<div class=\"gh\" style=\"grid-area:1/8\">Sun 20</div>", grid);
    }
}
