using System.ComponentModel.DataAnnotations;

namespace Calendar.Web.Feeds;

/// <summary>Settings under "Calendar". Feed links come from a Kubernetes Secret (Calendar__Feeds__N__Url).</summary>
public sealed class CalendarOptions
{
    public const string Section = "Calendar";

    /// <summary>
    /// Private (the default): the full calendar, behind Cloudflare Access. Public: no login, and only when
    /// the owner is busy, never what or from which calendar.
    /// </summary>
    public CalendarMode Mode { get; set; } = CalendarMode.Private;

    public List<FeedOptions> Feeds { get; set; } = [];

    /// <summary>The heading of the public page, e.g. "Nuno's availability".</summary>
    [Required]
    public string PublicTitle { get; set; } = "Availability";

    /// <summary>The time zone the calendar is shown in (IANA or Windows name).</summary>
    [Required]
    public string TimeZone { get; set; } = "Europe/Lisbon";

    /// <summary>How often every feed is fetched again.</summary>
    [Range(1, 1440)]
    public int RefreshMinutes { get; set; } = 15;

    /// <summary>Events kept from this many days ago...</summary>
    [Range(0, 366)]
    public int DaysBack { get; set; } = 14;

    /// <summary>...up to this many days ahead.</summary>
    [Range(1, 732)]
    public int DaysAhead { get; set; } = 62;
}

public sealed class FeedOptions
{
    /// <summary>Shown on the page, e.g. "Work".</summary>
    [Required]
    public string Name { get; set; } = "";

    /// <summary>CSS colour of this calendar's events.</summary>
    public string Color { get; set; } = "#57606a";

    /// <summary>The secret ICS link (https:// or webcal://). Never logged or shown.</summary>
    [Required]
    public string Url { get; set; } = "";

    /// <summary>webcal:// is https:// for calendar apps; HttpClient needs the real scheme.</summary>
    public Uri FetchUri() =>
        new(Url.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase) ? "https://" + Url["webcal://".Length..] : Url);
}

public enum CalendarMode
{
    Private,
    Public,
}
