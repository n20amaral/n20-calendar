using Calendar.Web.Feeds;

namespace Calendar.Web.Views;

public sealed record EventBlock(CalendarEvent Event, TimeOnly Start, TimeOnly End, int TopMinutes, int LengthMinutes, int Lane, int Lanes);

public sealed record DayColumn(DateOnly Date, IReadOnlyList<CalendarEvent> AllDay, IReadOnlyList<EventBlock> Blocks);

public sealed record Week(DateOnly Monday, IReadOnlyList<DayColumn> Days, (int First, int Last) Hours)
{
    public int TotalMinutes => (Hours.Last - Hours.First) * 60;
}

public static class WeekLayout
{
    public static DateOnly MondayOf(DateOnly day) => throw new NotImplementedException();

    public static Week Build(IEnumerable<CalendarEvent> events, DateOnly monday, TimeZoneInfo zone) =>
        throw new NotImplementedException();
}
