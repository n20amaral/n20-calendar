using Calendar.Web;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Calendar.Tests;

/// <summary>
/// Every page shows which release is running. CI builds a tag vX.Y.Z with -p:Version=X.Y.Z, which becomes the
/// assembly's informational version; the SDK appends "+commit" to it, which the page leaves out.
/// </summary>
public class AppVersionTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("0.1.0", "v0.1.0")]
    [InlineData("0.1.0+7aaee77a2f4c9a4b4cb834aa5b972f5d617df829", "v0.1.0")]
    [InlineData("0.0.0-dev+abc", "v0.0.0-dev")]
    public void The_version_shows_the_release_without_build_metadata(string informational, string shown)
    {
        Assert.Equal(shown, AppVersion.Format(informational));
    }

    [Fact]
    public void A_build_without_a_release_version_says_it_is_a_dev_build()
    {
        Assert.Equal("v0.0.0-dev", AppVersion.Current);
    }

    [Fact]
    public async Task The_calendar_page_shows_the_running_version_in_the_sidebar()
    {
        var html = await factory.CreateClient().GetStringAsync("/", Ct);

        Assert.Contains($"<span class=\"version\" title=\"Running version\">{AppVersion.Current}</span>", html);
    }
}
