using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Calendar.Web.Auth;

/// <summary>
/// Cloudflare Access has no OIDC discovery document, only a JWKS at
/// https://{team}.cloudflareaccess.com/cdn-cgi/access/certs. This turns that JWKS into the
/// configuration JwtBearer expects, so its ConfigurationManager caches and refreshes the keys
/// (Access rotates them every 6 weeks; an unknown kid triggers a refresh).
/// </summary>
public sealed class CloudflareAccessKeysRetriever : IConfigurationRetriever<OpenIdConnectConfiguration>
{
    public async Task<OpenIdConnectConfiguration> GetConfigurationAsync(
        string address, IDocumentRetriever retriever, CancellationToken cancel)
    {
        var json = await retriever.GetDocumentAsync(address, cancel);
        var keys = new JsonWebKeySet(json);

        var config = new OpenIdConnectConfiguration { JwksUri = address, JsonWebKeySet = keys };
        foreach (var key in keys.GetSigningKeys())
            config.SigningKeys.Add(key);
        return config;
    }
}
