using System.ComponentModel.DataAnnotations;

namespace Calendar.Web.Auth;

/// <summary>Settings of the Cloudflare Access application in front of the calendar.</summary>
public sealed class CloudflareAccessOptions
{
    public const string Section = "CloudflareAccess";

    /// <summary>The team domain, e.g. https://n20.cloudflareaccess.com. Also the token issuer.</summary>
    [Required, Url]
    public string TeamDomain { get; set; } = "";

    /// <summary>The Access application's Application Audience (AUD) tag.</summary>
    [Required]
    public string Audience { get; set; } = "";

    public string CertsUrl => TeamDomain.TrimEnd('/') + "/cdn-cgi/access/certs";

    /// <summary>
    /// Ends the Access session for every app (team-domain logout), then sends the user to <paramref name="returnTo"/>,
    /// which must be the team domain or an Access application domain.
    /// </summary>
    public string LogoutUrl(string returnTo) =>
        TeamDomain.TrimEnd('/') + "/cdn-cgi/access/logout?returnTo=" + Uri.EscapeDataString(returnTo);
}
