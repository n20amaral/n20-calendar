using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Calendar.Web.Auth;
using Calendar.Web.Feeds;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Calendar.Tests;

/// <summary>
/// The app in memory as it runs behind Cloudflare Access, except that the signing keys come
/// from <see cref="TestTokens"/> instead of https://{team}.cloudflareaccess.com/cdn-cgi/access/certs.
/// </summary>
public class CalendarFactory : WebApplicationFactory<Program>
{
    public const string TeamDomain = "https://n20-test.cloudflareaccess.com";
    public const string Audience = "test-aud-tag";

    /// <summary>The calendar feeds the app reads, instead of the internet.</summary>
    public FakeFeeds Feeds { get; } = new();

    public CapturedLogs Logs { get; } = new();

    /// <summary>"Now" for the app: Monday 14 December 2026, 15:30 in Lisbon (UTC+0 in winter).</summary>
    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 14, 15, 30, 0, TimeSpan.Zero));

    /// <summary>Extra settings, e.g. Calendar:Feeds:0:Url, applied before the app starts.</summary>
    public Dictionary<string, string> Settings { get; } = [];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("CloudflareAccess:TeamDomain", TeamDomain);
        builder.UseSetting("CloudflareAccess:Audience", Audience);
        foreach (var (key, value) in Settings)
            builder.UseSetting(key, value);
        builder.ConfigureLogging(logging => logging.AddProvider(Logs));

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Time);
            services.AddHttpClient(FeedRefresher.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => Feeds);
            services.PostConfigure<JwtBearerOptions>(CloudflareAccessDefaults.AuthenticationScheme, o =>
            {
                var config = new OpenIdConnectConfiguration { Issuer = TeamDomain };
                config.SigningKeys.Add(TestTokens.SigningKey);
                o.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(config);
            });
        });
    }

    /// <summary>Sends requests as Cloudflare Access would, with a valid token for <paramref name="email"/>.</summary>
    public HttpClient CreateSignedInClient(string email = "owner@example.com")
    {
        var client = CreateClient(new() { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(CloudflareAccessDefaults.HeaderName, TestTokens.Create(email));
        return client;
    }
}

public static class TestTokens
{
    public static readonly RsaSecurityKey SigningKey = NewKey("test-kid");
    public static readonly RsaSecurityKey OtherKey = NewKey("other-kid");

    private static RsaSecurityKey NewKey(string kid) => new(RSA.Create(2048)) { KeyId = kid };

    /// <summary>A token shaped like the one Cloudflare Access puts in Cf-Access-Jwt-Assertion.</summary>
    public static string Create(
        string email,
        string? audience = null,
        string? issuer = null,
        DateTime? expires = null,
        SecurityKey? key = null)
    {
        var now = DateTime.UtcNow;
        var handler = new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler();
        return handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer ?? CalendarFactory.TeamDomain,
            Audience = audience ?? CalendarFactory.Audience,
            IssuedAt = now.AddMinutes(-5),
            NotBefore = now.AddMinutes(-5),
            Expires = expires ?? now.AddHours(1),
            Claims = new Dictionary<string, object> { ["email"] = email, ["type"] = "app" },
            SigningCredentials = new SigningCredentials(key ?? SigningKey, SecurityAlgorithms.RsaSha256),
        });
    }
}
