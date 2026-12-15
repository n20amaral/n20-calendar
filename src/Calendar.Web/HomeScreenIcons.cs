using Calendar.Web.Feeds;
using Microsoft.Extensions.Options;

namespace Calendar.Web;

/// <summary>The home-screen app icons: "mycal" for the private calendar, "cal" for the public one.</summary>
public static class HomeScreenIcons
{
    /// <summary>Static files any browser or iOS may fetch without logging in: app icons and manifests.</summary>
    public static bool IsPublicAsset(string route) =>
        route.StartsWith("icons/", StringComparison.Ordinal) ||
        route.EndsWith(".webmanifest", StringComparison.Ordinal);

    public static IResult AppleTouchIcon(IOptions<CalendarOptions> options, IWebHostEnvironment env) =>
        Icon(env, $"{Prefix(options)}-apple-touch-icon.png", "image/png");

    public static IResult Favicon(IOptions<CalendarOptions> options, IWebHostEnvironment env) =>
        Icon(env, $"{Prefix(options)}-favicon.ico", "image/x-icon");

    private static string Prefix(IOptions<CalendarOptions> options) =>
        options.Value.Mode == CalendarMode.Public ? "public" : "private";

    private static IResult Icon(IWebHostEnvironment env, string file, string contentType) =>
        Results.File(env.WebRootFileProvider.GetFileInfo($"icons/{file}").CreateReadStream(), contentType);
}
