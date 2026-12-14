using System.Net;
using Microsoft.Extensions.Options;

namespace Calendar.Web.Feeds;

/// <summary>Fetches every feed when the app starts, then every <see cref="CalendarOptions.RefreshMinutes"/>.</summary>
public sealed partial class FeedRefresher(
    IHttpClientFactory http,
    FeedCache cache,
    IOptions<CalendarOptions> options,
    TimeProvider time,
    ILogger<FeedRefresher> logger) : BackgroundService
{
    public const string HttpClientName = "feeds";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var every = TimeSpan.FromMinutes(options.Value.RefreshMinutes);
        while (!stoppingToken.IsCancellationRequested)
        {
            await RefreshAllAsync(stoppingToken);
            cache.FirstRefreshDone();
            try
            {
                await Task.Delay(every, time, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    public Task RefreshAllAsync(CancellationToken ct) =>
        Task.WhenAll(options.Value.Feeds.Select(feed => RefreshAsync(feed, ct)));

    private async Task RefreshAsync(FeedOptions feed, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var today = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
        try
        {
            var client = http.CreateClient(HttpClientName);
            using var response = await client.GetAsync(feed.FetchUri(), ct);
            if (!response.IsSuccessStatusCode)
                throw new FeedFetchException($"HTTP {(int)response.StatusCode}");

            var ics = await response.Content.ReadAsStringAsync(ct);
            var events = IcsParser.Parse(
                ics, feed.Name, today.AddDays(-options.Value.DaysBack), today.AddDays(options.Value.DaysAhead));
            if (options.Value.Mode == CalendarMode.Public)
                events = BusyOnly(events);
            cache.Loaded(feed.Name, events, now);
            LogLoaded(feed.Name, events.Count);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception e)
        {
            // Only a short reason: exception messages can carry the host or the whole link.
            var reason = e switch
            {
                FeedFetchException f => f.Message,
                FeedFormatException => "not a calendar",
                HttpRequestException { StatusCode: HttpStatusCode status } => $"HTTP {(int)status}",
                HttpRequestException or TaskCanceledException => "unreachable",
                _ => e.GetType().Name,
            };
            cache.Failed(feed.Name, reason);
            LogFailed(feed.Name, reason);
        }
    }

    /// <summary>
    /// The public instance never keeps what an event is or which calendar it came from, not even in memory:
    /// only the busy times survive.
    /// </summary>
    private static List<CalendarEvent> BusyOnly(IReadOnlyList<CalendarEvent> events) =>
        events.Where(e => e.Busy).Select(e => e with { Title = IcsParser.UntitledTitle, Source = "" }).ToList();

    [LoggerMessage(LogLevel.Information, "Feed {Feed}: {Count} events")]
    private partial void LogLoaded(string feed, int count);

    [LoggerMessage(LogLevel.Warning, "Feed {Feed} failed: {Reason}; keeping its last events")]
    private partial void LogFailed(string feed, string reason);

    private sealed class FeedFetchException(string message) : Exception(message);
}
