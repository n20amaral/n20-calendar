using System.Globalization;

namespace Calendar.Web.Views;

/// <summary>
/// The sidebar's month: the month that holds <paramref name="shown"/>, with today and the days on screen
/// [<paramref name="from"/>, <paramref name="to"/>) marked, and each week linking to <paramref name="href"/> of its Monday.
/// </summary>
public sealed class MonthGrid(DateOnly shown, DateOnly today, DateOnly from, DateOnly to, Func<DateOnly, string> href)
{
    private readonly DateOnly _first = new(shown.Year, shown.Month, 1);

    public string Title => _first.ToString("MMMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>The weeks (Monday first) of the month; null = a day of another month.</summary>
    public IReadOnlyList<DateOnly?[]> Weeks
    {
        get
        {
            var rows = new List<DateOnly?[]>();
            for (var monday = WeekLayout.MondayOf(_first); monday.Month == _first.Month || monday < _first; monday = monday.AddDays(7))
                rows.Add(Enumerable.Range(0, 7).Select(i => monday.AddDays(i))
                    .Select(d => d.Month == _first.Month ? d : (DateOnly?)null).ToArray());
            return rows;
        }
    }

    public string Href(DateOnly day) => href(WeekLayout.MondayOf(day));

    public string? ClassOf(DateOnly day) => day == today ? "td" : (day >= from && day < to ? "wk" : null);
}
