using System.Buffers.Binary;
using System.Net;
using System.Text.Json;
using Calendar.Web.Feeds;
using Microsoft.Extensions.DependencyInjection;

namespace Calendar.Tests;

/// <summary>
/// "Add to Home Screen" (iPhone) and "Install app" (Android) give each instance its own app: the private
/// calendar (mycal.n20.space) is "mycal" with a red page and amber lock, the public busy-only one
/// (cal.n20.space) is "cal" with a grey page and green dot, so both can sit on the same phone.
/// </summary>
public class HomeScreenAppTests : IAsyncLifetime
{
    private const string WorkUrl = "https://feeds.test/work.ics";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly CalendarFactory _private = NewFactory("Private");
    private readonly CalendarFactory _public = NewFactory("Public");

    private static CalendarFactory NewFactory(string mode)
    {
        var factory = new CalendarFactory
        {
            Settings =
            {
                ["Calendar:Mode"] = mode,
                ["Calendar:Feeds:0:Name"] = "Work",
                ["Calendar:Feeds:0:Url"] = WorkUrl,
            },
        };
        factory.Feeds.Serve(WorkUrl, FakeFeeds.Ics(("Daily standup", new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero), 30)));
        return factory;
    }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        await _private.DisposeAsync();
        await _public.DisposeAsync();
    }

    private static async Task<HttpResponseMessage> Get(CalendarFactory factory, HttpClient client, string path)
    {
        await factory.Services.GetRequiredService<FeedCache>().FirstRefresh.WaitAsync(Ct);
        return await client.GetAsync(path, Ct);
    }

    private Task<HttpResponseMessage> GetPrivate(string path) => Get(_private, _private.CreateSignedInClient(), path);

    private Task<HttpResponseMessage> GetPublic(string path) => Get(_public, _public.CreateClient(new() { AllowAutoRedirect = false }), path);

    // The private host is all behind Cloudflare Access, and browsers fetch a manifest without cookies
    // unless the link asks for them: use-credentials sends the Access cookie, so Access lets it through.
    [Theory]
    [InlineData("/", "<link rel=\"manifest\" href=\"manifest-private.webmanifest\" crossorigin=\"use-credentials\"")]
    [InlineData("/", "<link rel=\"apple-touch-icon\" sizes=\"180x180\" href=\"/icons/private-apple-touch-icon.png\"")]
    [InlineData("/", "<link rel=\"icon\" type=\"image/png\" href=\"icons/private-favicon-32.png\"")]
    [InlineData("/", "<meta name=\"apple-mobile-web-app-title\" content=\"mycal\"")]
    [InlineData("/", "<meta name=\"apple-mobile-web-app-capable\" content=\"yes\"")]
    [InlineData("/", "<meta name=\"mobile-web-app-capable\" content=\"yes\"")]
    [InlineData("/", "<meta name=\"theme-color\" content=\"#ffffff\"")]
    [InlineData("/agenda", "<link rel=\"manifest\" href=\"manifest-private.webmanifest\" crossorigin=\"use-credentials\"")]
    [InlineData("/agenda", "<meta name=\"apple-mobile-web-app-title\" content=\"mycal\"")]
    public async Task Private_pages_link_the_mycal_app(string path, string tag)
    {
        var html = await (await GetPrivate(path)).Content.ReadAsStringAsync(Ct);

        Assert.Contains(tag, html);
        Assert.DoesNotContain("manifest-public", html);
    }

    [Theory]
    [InlineData("<link rel=\"manifest\" href=\"manifest-public.webmanifest\"")]
    [InlineData("<link rel=\"apple-touch-icon\" sizes=\"180x180\" href=\"/icons/public-apple-touch-icon.png\"")]
    [InlineData("<link rel=\"icon\" type=\"image/png\" href=\"icons/public-favicon-32.png\"")]
    [InlineData("<meta name=\"apple-mobile-web-app-title\" content=\"cal\"")]
    [InlineData("<meta name=\"apple-mobile-web-app-capable\" content=\"yes\"")]
    [InlineData("<meta name=\"mobile-web-app-capable\" content=\"yes\"")]
    public async Task The_public_page_links_the_cal_app(string tag)
    {
        var html = await (await GetPublic("/")).Content.ReadAsStringAsync(Ct);

        Assert.Contains(tag, html);
        Assert.DoesNotContain("manifest-private", html);
        Assert.DoesNotContain("mycal", html);
    }

    [Theory]
    [InlineData("Private", "/manifest-private.webmanifest", "mycal", "private")]
    [InlineData("Public", "/manifest-public.webmanifest", "cal", "public")]
    public async Task Each_manifest_is_a_standalone_app_that_opens_the_calendar(string mode, string path, string name, string icons)
    {
        var response = mode == "Private" ? await GetPrivate(path) : await GetPublic(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/manifest+json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        var root = json.RootElement;
        Assert.Equal("/", root.GetProperty("id").GetString());
        Assert.Equal(name, root.GetProperty("name").GetString());
        Assert.Equal(name, root.GetProperty("short_name").GetString());
        Assert.Equal("/", root.GetProperty("start_url").GetString());
        Assert.Equal("/", root.GetProperty("scope").GetString());
        Assert.Equal("standalone", root.GetProperty("display").GetString());

        var listed = root.GetProperty("icons").EnumerateArray().ToList();
        Assert.Contains(listed, i => i.GetProperty("src").GetString() == $"/icons/{icons}-icon-192.png" && i.GetProperty("sizes").GetString() == "192x192");
        Assert.Contains(listed, i => i.GetProperty("src").GetString() == $"/icons/{icons}-icon-512.png" && i.GetProperty("sizes").GetString() == "512x512");
        Assert.Contains(listed, i => i.GetProperty("src").GetString() == $"/icons/{icons}-icon-maskable-512.png" && i.GetProperty("purpose").GetString() == "maskable");
    }

    [Theory]
    [InlineData("private-icon-192.png", 192)]
    [InlineData("private-icon-512.png", 512)]
    [InlineData("private-icon-maskable-512.png", 512)]
    [InlineData("private-apple-touch-icon.png", 180)]
    [InlineData("private-favicon-32.png", 32)]
    [InlineData("public-icon-192.png", 192)]
    [InlineData("public-icon-512.png", 512)]
    [InlineData("public-icon-maskable-512.png", 512)]
    [InlineData("public-apple-touch-icon.png", 180)]
    [InlineData("public-favicon-32.png", 32)]
    public async Task Icons_are_square_PNGs_of_their_size(string file, int size)
    {
        var response = await GetPublic($"/icons/{file}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        var png = await response.Content.ReadAsByteArrayAsync(Ct);
        // PNG signature, then the IHDR chunk: width and height as big-endian ints at bytes 16 and 20.
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], png[..4]);
        Assert.Equal(size, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)));
        Assert.Equal(size, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)));
    }

    [Fact]
    public async Task The_private_manifest_still_needs_Cloudflare_Access()
    {
        var response = await Get(_private, _private.CreateClient(new() { AllowAutoRedirect = false }), "/manifest-private.webmanifest");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
