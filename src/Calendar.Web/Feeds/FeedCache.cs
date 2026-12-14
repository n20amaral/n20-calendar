using Microsoft.Extensions.Options;

namespace Calendar.Web.Feeds;

/// <summary>How one calendar is doing: when it last loaded, and why the latest fetch failed, if it did.</summary>
public sealed record FeedSource(string Name, string Color, DateTimeOffset? LastSuccess, string? Error);

/// <summary>
/// The latest events of every feed, in memory only: nothing about the calendars is ever written to disk.
/// Each replica keeps its own copy.
/// </summary>
public sealed class FeedCache(IOptions<CalendarOptions> options)
{
    private sealed record Entry(FeedSource Source, IReadOnlyList<CalendarEvent> Events);

    private readonly Lock _lock = new();
    private readonly Dictionary<string, Entry> _entries = options.Value.Feeds.ToDictionary(
        f => f.Name, f => new Entry(new FeedSource(f.Name, f.Color, null, null), []));
    private readonly IReadOnlyList<string> _order = options.Value.Feeds.Select(f => f.Name).ToList();
    private readonly TaskCompletionSource _firstRefresh = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completes once every feed has been tried once, whether it loaded or not.</summary>
    public Task FirstRefresh => _firstRefresh.Task;

    public void FirstRefreshDone() => _firstRefresh.TrySetResult();

    public void Loaded(string name, IReadOnlyList<CalendarEvent> events, DateTimeOffset at)
    {
        lock (_lock)
            _entries[name] = new Entry(_entries[name].Source with { LastSuccess = at, Error = null }, events);
    }

    /// <summary>Keeps the events of the last successful fetch, so a short outage shows stale data, not none.</summary>
    public void Failed(string name, string error)
    {
        lock (_lock)
            _entries[name] = _entries[name] with { Source = _entries[name].Source with { Error = error } };
    }

    /// <summary>Every calendar's events, merged in start order.</summary>
    public IReadOnlyList<CalendarEvent> Events()
    {
        lock (_lock)
            return _entries.Values.SelectMany(e => e.Events).OrderBy(e => e.Start).ThenBy(e => e.Source).ToList();
    }

    /// <summary>The calendars, in the order they are configured.</summary>
    public IReadOnlyList<FeedSource> Sources()
    {
        lock (_lock)
            return _order.Select(name => _entries[name].Source).ToList();
    }
}
