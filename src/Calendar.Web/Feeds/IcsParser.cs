namespace Calendar.Web.Feeds;

public static class IcsParser
{
    public static IReadOnlyList<CalendarEvent> Parse(string ics, string source, DateTimeOffset from, DateTimeOffset to) =>
        throw new NotImplementedException();
}

public sealed class FeedFormatException(string message, Exception? inner = null) : Exception(message, inner);
