using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.Extensions.WebEncoders;
using Calendar.Web;
using Calendar.Web.Auth;
using Calendar.Web.Components;
using Calendar.Web.Feeds;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

// Static server rendering only: the calendar is view-only, so pages need no circuit and
// any replica can answer any request (no sticky sessions).
builder.Services.AddRazorComponents();
// Pages are UTF-8: write "–" and "ção" as they are instead of as &#x2013; escapes. Markup characters are still escaped.
builder.Services.Configure<WebEncoderOptions>(o => o.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));
if (builder.Configuration.GetValue<CalendarMode>("Calendar:Mode") == CalendarMode.Public)
{
    // Public: on the open internet with no login. It only ever holds busy times (FeedRefresher drops the rest).
    builder.Services.AddAuthentication();
    builder.Services.AddAuthorization();
}
else
{
    // Private: every request needs the Cloudflare Access token, not just the ones Access lets through.
    builder.Services.AddCloudflareAccessForEverything();
}
builder.Services.AddOptions<CalendarOptions>()
    .BindConfiguration(CalendarOptions.Section)
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<FeedCache>();
builder.Services.AddSingleton<FeedRefresher>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<FeedRefresher>());
// HttpClient logs every request URL by default; a feed URL is a secret, so it gets no loggers.
builder.Services.AddHttpClient(FeedRefresher.HttpClientName, c =>
    {
        c.Timeout = TimeSpan.FromSeconds(30);
        c.DefaultRequestHeaders.UserAgent.ParseAdd("n20-calendar");
    })
    .RemoveAllLoggers();

builder.Services.AddHealthChecks()
    // Not ready until every feed was tried once, so a new pod never shows an empty calendar.
    .AddCheck<FeedsReadyCheck>("feeds", tags: ["ready"]);

var app = builder.Build();

// No HTTPS redirection or HSTS: TLS ends at Cloudflare, and cloudflared
// reaches the pod over plain HTTP inside the cluster.

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

// Liveness: the process is up. Runs no registered checks, so a broken dependency
// never makes Kubernetes restart the pod.
app.MapHealthChecks("/healthz", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
// Readiness: checks tagged "ready".
app.MapHealthChecks("/readyz", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") }).AllowAnonymous();

// Home screen icons and manifests need no Access token: Edge on iPhone hands "Add to Home Screen" to iOS,
// which fetches the icon itself without the Access cookie. They hold nothing private (they are in the repo),
// and Cloudflare Access bypasses the same paths on the private host.
app.MapStaticAssets().Add(endpoint =>
{
    if (endpoint is RouteEndpointBuilder { RoutePattern.RawText: { } route } && HomeScreenIcons.IsPublicAsset(route))
        endpoint.Metadata.Add(new AllowAnonymousAttribute());
});
// iOS asks for these conventional paths when a page is added without Safari; each instance answers with its own icon.
app.MapGet("/apple-touch-icon.png", HomeScreenIcons.AppleTouchIcon).AllowAnonymous();
app.MapGet("/apple-touch-icon-precomposed.png", HomeScreenIcons.AppleTouchIcon).AllowAnonymous();
app.MapGet("/favicon.ico", HomeScreenIcons.Favicon).AllowAnonymous();
app.MapRazorComponents<App>();

app.Run();

public partial class Program;
