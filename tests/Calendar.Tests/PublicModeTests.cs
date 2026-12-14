using System.Net;
using Calendar.Web.Feeds;
using Microsoft.Extensions.DependencyInjection;

namespace Calendar.Tests;

/// <summary>
/// Calendar:Mode=Public is the instance on the open internet (cal.n20.space): no login, and it shows only
/// when its owner is busy. No title, calendar name or colour reaches the page, or even stays in memory.
/// </summary>
public class PublicModeTests : IAsyncLifetime
{
    private const string WorkUrl = "https://feeds.test/work.ics";
    private const string ICloudUrl = "https://feeds.test/icloud.ics";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly CalendarFactory _factory = new()
    {
        Settings =
        {
            ["Calendar:Mode"] = "Public",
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
            ("Sprint planning", Utc(14, 10), 90)));
        _factory.Feeds.Serve(ICloudUrl, FakeFeeds.Ics(("Dentist appointment", Utc(14, 11), 60)));
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private async Task<HttpResponseMessage> Get(string path)
    {
        var client = _factory.CreateClient(new() { AllowAutoRedirect = false });
        await _factory.Services.GetRequiredService<FeedCache>().FirstRefresh.WaitAsync(Ct);
        return await client.GetAsync(path, Ct);
    }

    [Fact]
    public async Task The_page_needs_no_login()
    {
        var response = await Get("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task The_page_shows_merged_busy_times()
    {
        var html = await (await Get("/")).Content.ReadAsStringAsync(Ct);

        Assert.Contains("09:00–09:30", html);
        Assert.Contains("10:00–12:00", html); // planning 10:00–11:30 and the dentist 11:00–12:00, merged
    }

    [Fact]
    public async Task The_page_names_no_event_and_no_calendar()
    {
        var html = await (await Get("/")).Content.ReadAsStringAsync(Ct);

        foreach (var secret in new[] { "standup", "Sprint", "Dentist", "Work", "iCloud", "#2f7d5b", "#c2410c" })
            Assert.DoesNotContain(secret, html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_failing_calendar_is_not_named_either()
    {
        _factory.Feeds.Fail(ICloudUrl);

        var html = await (await Get("/")).Content.ReadAsStringAsync(Ct);

        Assert.DoesNotContain("iCloud", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Titles_and_calendar_names_are_dropped_as_soon_as_a_feed_is_read()
    {
        await Get("/healthz");

        var events = _factory.Services.GetRequiredService<FeedCache>().Events();
        Assert.Equal(3, events.Count);
        Assert.All(events, e => { Assert.Equal("Busy", e.Title); Assert.Equal("", e.Source); });
    }

    [Theory]
    [InlineData("/agenda")]
    [InlineData("/agenda?week=2026-12-14")]
    public async Task The_private_views_do_not_exist(string path)
    {
        var response = await Get(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task It_runs_without_any_Cloudflare_Access_settings()
    {
        await using var factory = new CalendarFactory
        {
            Settings =
            {
                ["Calendar:Mode"] = "Public",
                ["CloudflareAccess:TeamDomain"] = "",
                ["CloudflareAccess:Audience"] = "",
            },
        };

        var response = await factory.CreateClient().GetAsync("/", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task It_shows_two_weeks_from_this_Monday_with_today_and_the_now_line()
    {
        var html = await (await Get("/")).Content.ReadAsStringAsync(Ct);

        Assert.Contains("14 – 27 Dec 2026", html);
        Assert.Contains("Sun 27", html);
        Assert.DoesNotContain("Mon 28", html);
        Assert.Contains("strip today", html);
        Assert.Contains("now-v", html);
    }

    [Fact]
    public async Task Prev_and_next_move_two_weeks()
    {
        var html = await (await Get("/?from=2026-12-16")).Content.ReadAsStringAsync(Ct);

        Assert.Contains("14 – 27 Dec 2026", html);
        Assert.Contains("href=\"/?from=2026-11-30\"", html);
        Assert.Contains("href=\"/?from=2026-12-28\"", html);
    }

    [Fact]
    public async Task A_busy_all_day_event_fills_its_day()
    {
        _factory.Feeds.Serve(ICloudUrl,
            "BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//test//EN\r\nBEGIN:VEVENT\r\nUID:1\r\n"
            + "DTSTART;VALUE=DATE:20261225\r\nDTEND;VALUE=DATE:20261226\r\nSUMMARY:Christmas\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n");

        var html = await (await Get("/")).Content.ReadAsStringAsync(Ct);

        Assert.Contains("Busy all day", html);
        Assert.DoesNotContain("Christmas", html);
    }

    [Fact]
    public async Task It_says_which_time_zone_the_times_are_in_and_when_it_last_updated()
    {
        var html = await (await Get("/")).Content.ReadAsStringAsync(Ct);

        Assert.Contains("Times in Lisbon", html);
        Assert.Contains("Updated 15:30", html);
    }
}
