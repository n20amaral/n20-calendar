namespace Calendar.Web.Feeds;

public sealed record FeedSource(string Name, string Color, DateTimeOffset? LastSuccess, string? Error);

public sealed class FeedCache
{
    public Task FirstRefresh => throw new NotImplementedException();
    public IReadOnlyList<CalendarEvent> Events() => throw new NotImplementedException();
    public IReadOnlyList<FeedSource> Sources() => throw new NotImplementedException();
}
