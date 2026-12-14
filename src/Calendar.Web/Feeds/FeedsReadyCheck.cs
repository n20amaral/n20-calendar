using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Calendar.Web.Feeds;

/// <summary>Ready once every feed was tried once. A failing feed afterwards does not make the pod unready.</summary>
public sealed class FeedsReadyCheck(FeedCache cache) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default) =>
        Task.FromResult(cache.FirstRefresh.IsCompletedSuccessfully
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("feeds not loaded yet"));
}
