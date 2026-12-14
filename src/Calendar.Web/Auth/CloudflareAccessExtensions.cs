using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Calendar.Web.Auth;

// Same as n20-dashboard and n20-pad (one repo per app); a shared package could replace both later.
public static class CloudflareAccessExtensions
{
    /// <summary>
    /// Every request must carry the JWT Cloudflare Access adds in the
    /// Cf-Access-Jwt-Assertion header, so a request that reaches the pod without going through
    /// Access gets nothing. Endpoints opt out with AllowAnonymous (the Kubernetes probes).
    /// </summary>
    public static IServiceCollection AddCloudflareAccessForEverything(this IServiceCollection services)
    {
        services.AddOptions<CloudflareAccessOptions>()
            .BindConfiguration(CloudflareAccessOptions.Section)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddAuthentication(CloudflareAccessDefaults.AuthenticationScheme)
            .AddJwtBearer(CloudflareAccessDefaults.AuthenticationScheme, _ => { });

        services.AddOptions<JwtBearerOptions>(CloudflareAccessDefaults.AuthenticationScheme)
            .Configure<IOptions<CloudflareAccessOptions>>((o, access) =>
            {
                var cf = access.Value;
                o.MapInboundClaims = false;
                o.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
                    cf.CertsUrl, new CloudflareAccessKeysRetriever(), new HttpDocumentRetriever());
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = cf.TeamDomain.TrimEnd('/'),
                    ValidAudience = cf.Audience,
                    ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                    NameClaimType = "email",
                };
                o.Events = new JwtBearerEvents
                {
                    OnMessageReceived = ctx =>
                    {
                        ctx.Token = ctx.Request.Headers[CloudflareAccessDefaults.HeaderName].FirstOrDefault();
                        return Task.CompletedTask;
                    },
                };
            });

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build());
        return services;
    }
}
