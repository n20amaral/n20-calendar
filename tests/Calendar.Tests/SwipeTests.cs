using System.Net;
using System.Text.RegularExpressions;
using Calendar.Web.Feeds;
using Microsoft.Extensions.DependencyInjection;

namespace Calendar.Tests;

/// <summary>
/// On a phone, swiping left or right moves to the next or previous week (two weeks on the public page).
/// A small script follows the ‹ and › links, marked rel="prev" and rel="next"; without it the buttons still work.
/// </summary>
public class SwipeTests : IAsyncLifetime
{
    private const string WorkUrl = "https://feeds.test/work.ics";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly CalendarFactory _private = NewFactory("Private");
    private readonly CalendarFactory _public = NewFactory("Public");

    private static CalendarFactory NewFactory(string mode)
    {
        var factory = new CalendarFactory
        {
            Settings =
            {
                ["Calendar:Mode"] = mode,
                ["Calendar:Feeds:0:Name"] = "Work",
                ["Calendar:Feeds:0:Url"] = WorkUrl,
            },
        };
        factory.Feeds.Serve(WorkUrl, FakeFeeds.Ics(("Daily standup", new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero), 30)));
        return factory;
    }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        await _private.DisposeAsync();
        await _public.DisposeAsync();
    }

    private async Task<string> Page(CalendarFactory factory, HttpClient client, string path)
    {
        await factory.Services.GetRequiredService<FeedCache>().FirstRefresh.WaitAsync(Ct);
        var response = await client.GetAsync(path, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync(Ct);
    }

    private Task<string> PrivatePage(string path) => Page(_private, _private.CreateSignedInClient(), path);

    private Task<string> PublicPage(string path) => Page(_public, _public.CreateClient(), path);

    [Theory]
    [InlineData("/?week=2026-12-16", "/?week=2026-12-07", "/?week=2026-12-21")]
    [InlineData("/agenda?week=2026-12-16", "/agenda?week=2026-12-07", "/agenda?week=2026-12-21")]
    public async Task Private_prev_and_next_weeks_are_marked_for_swiping(string path, string prev, string next)
    {
        var html = await PrivatePage(path);

        Assert.Contains($"<a class=\"btn\" rel=\"prev\" href=\"{prev}\"", html);
        Assert.Contains($"<a class=\"btn\" rel=\"next\" href=\"{next}\"", html);
    }

    [Fact]
    public async Task Public_prev_and_next_two_weeks_are_marked_for_swiping()
    {
        var html = await PublicPage("/?from=2026-12-16");

        Assert.Contains("<a class=\"btn\" rel=\"prev\" href=\"/?from=2026-11-30\"", html);
        Assert.Contains("<a class=\"btn\" rel=\"next\" href=\"/?from=2026-12-28\"", html);
    }

    [Fact]
    public async Task Every_page_loads_the_swipe_script()
    {
        foreach (var html in new[] { await PrivatePage("/"), await PrivatePage("/agenda"), await PublicPage("/") })
            Assert.Matches(new Regex("<script src=\"js/swipe(\\.[a-z0-9]+)?\\.js\" defer></script>"), html);
    }

    [Fact]
    public async Task The_swipe_script_follows_the_prev_and_next_links()
    {
        var client = _public.CreateClient();
        var js = await client.GetStringAsync("/js/swipe.js", Ct);

        Assert.Contains("a[rel=\"prev\"]", js);
        Assert.Contains("a[rel=\"next\"]", js);
        Assert.Contains("touchstart", js);
        Assert.Contains("touchend", js);
    }
}
