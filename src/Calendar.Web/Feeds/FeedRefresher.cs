namespace Calendar.Web.Feeds;

public sealed class FeedRefresher
{
    public const string HttpClientName = "feeds";
    public Task RefreshAllAsync(CancellationToken ct) => throw new NotImplementedException();
}
