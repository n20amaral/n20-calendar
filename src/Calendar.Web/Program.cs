using Calendar.Web.Auth;
using Calendar.Web.Components;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

// Static server rendering only: the calendar is view-only, so pages need no circuit and
// any replica can answer any request (no sticky sessions).
builder.Services.AddRazorComponents();
// Private: every request needs the Cloudflare Access token, not just the ones Access lets through.
builder.Services.AddCloudflareAccessForEverything();
builder.Services.AddHealthChecks();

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

app.MapStaticAssets();
app.MapRazorComponents<App>();

app.Run();

public partial class Program;
