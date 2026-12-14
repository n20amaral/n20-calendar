namespace Calendar.Web.Feeds;

/// <summary>
/// One event as the calendar shows it: when, what, from which calendar, and whether it makes its owner busy.
/// Nothing else from the feed (location, description, attendees, links) is kept.
/// </summary>
public sealed record CalendarEvent(
    string Source, string Title, DateTimeOffset Start, DateTimeOffset End, bool AllDay, bool Busy = true);
