using System.Net;
using Calendar.Web.Feeds;
using Microsoft.Extensions.DependencyInjection;

namespace Calendar.Tests;

/// <summary>
/// The app fetches every feed when it starts and then every few minutes, and keeps the events in memory.
/// Feed links are secrets: anyone with one can read that calendar, so they never reach a log.
/// </summary>
public class FeedRefresherTests : IAsyncLifetime
{
    private const string WorkUrl = "https://outlook.office365.com/owa/calendar/abc/SECRET-WORK/calendar.ics";
    private const string ICloudUrl = "webcal://p01-caldav.icloud.com/published/2/SECRET-ICLOUD";
    private static readonly DateTimeOffset Soon = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero); // the factory's "now" is 14 Dec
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

    public ValueTask InitializeAsync()
    {
        _factory.Feeds.Serve(WorkUrl, FakeFeeds.Ics(("Daily standup", Soon, 30)));
        _factory.Feeds.Serve(ICloudUrl.Replace("webcal://", "https://"), FakeFeeds.Ics(("Gym", Soon.AddHours(10), 60)));
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private FeedCache Cache => _factory.Services.GetRequiredService<FeedCache>();
    private FeedRefresher Refresher => _factory.Services.GetRequiredService<FeedRefresher>();

    [Fact]
    public async Task Every_feed_is_fetched_when_the_app_starts()
    {
        _factory.CreateClient();
        await Cache.FirstRefresh.WaitAsync(Ct);

        Assert.Equal(["Daily standup", "Gym"], Cache.Events().Select(e => e.Title));
        Assert.Equal(["Work", "iCloud"], Cache.Events().Select(e => e.Source));
    }

    [Fact]
    public async Task A_webcal_link_is_fetched_over_https()
    {
        _factory.CreateClient();
        await Cache.FirstRefresh.WaitAsync(Ct);

        Assert.Contains(_factory.Feeds.Requests, u => u.Scheme == "https" && u.Host == "p01-caldav.icloud.com");
        Assert.DoesNotContain(_factory.Feeds.Requests, u => u.Scheme == "webcal");
    }

    [Fact]
    public async Task Each_feed_keeps_its_name_and_colour()
    {
        _factory.CreateClient();
        await Cache.FirstRefresh.WaitAsync(Ct);

        Assert.Equal([("Work", "#2f7d5b"), ("iCloud", "#c2410c")], Cache.Sources().Select(s => (s.Name, s.Color)));
    }

    [Fact]
    public async Task A_failing_feed_keeps_its_last_events_and_says_since_when()
    {
        _factory.CreateClient();
        await Cache.FirstRefresh.WaitAsync(Ct);
        var firstSuccess = Cache.Sources().Single(s => s.Name == "Work").LastSuccess;

        _factory.Feeds.Fail(WorkUrl, HttpStatusCode.ServiceUnavailable);
        _factory.Feeds.Serve(ICloudUrl.Replace("webcal://", "https://"), FakeFeeds.Ics(("Swim", Soon.AddHours(1), 60)));
        await Refresher.RefreshAllAsync(Ct);

        var work = Cache.Sources().Single(s => s.Name == "Work");
        Assert.NotNull(work.Error);
        Assert.Equal(firstSuccess, work.LastSuccess);
        Assert.Equal(["Daily standup", "Swim"], Cache.Events().Select(e => e.Title));
    }

    [Fact]
    public async Task A_feed_that_is_not_a_calendar_counts_as_failed()
    {
        // A revoked link often answers 200 with a sign-in page.
        _factory.Feeds.Serve(WorkUrl, "<html>Sign in</html>");
        _factory.CreateClient();
        await Cache.FirstRefresh.WaitAsync(Ct);

        Assert.NotNull(Cache.Sources().Single(s => s.Name == "Work").Error);
        Assert.Equal(["Gym"], Cache.Events().Select(e => e.Title));
    }

    [Fact]
    public async Task Feed_links_never_reach_the_logs()
    {
        _factory.Feeds.Fail(WorkUrl);
        _factory.CreateClient();
        await Cache.FirstRefresh.WaitAsync(Ct);
        await Refresher.RefreshAllAsync(Ct);

        Assert.NotEmpty(_factory.Logs.Lines);
        Assert.DoesNotContain(_factory.Logs.Lines, l => l.Contains("SECRET", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(_factory.Logs.Lines, l => l.Contains("icloud.com") || l.Contains("office365.com"));
    }

    [Fact]
    public async Task The_pod_is_ready_only_after_the_first_refresh()
    {
        // Otherwise a new pod would show an empty calendar for its first seconds.
        _factory.Feeds.Gate = new TaskCompletionSource();
        var client = _factory.CreateClient();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/readyz", Ct)).StatusCode);

        _factory.Feeds.Gate.SetResult();
        await Cache.FirstRefresh.WaitAsync(Ct);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/readyz", Ct)).StatusCode);
    }
}
