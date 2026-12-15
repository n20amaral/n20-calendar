# n20-calendar

A private, view-only calendar that merges several calendars (Outlook.com, iCloud, Microsoft 365)
into one week view, for the n20 homelab. Each event shows only its time and title.

- .NET 10, Blazor static server rendering (no circuit, no custom JavaScript)
- Feeds are secret ICS links, passed in from a Kubernetes Secret; nothing is stored
- Behind Cloudflare Access: every request needs a valid `Cf-Access-Jwt-Assertion`
- Container image `ghcr.io/n20amaral/n20-calendar`, Helm chart `oci://ghcr.io/n20amaral/charts/n20-calendar`

## Home screen app

Both instances can be added to a phone's home screen (Safari: Share > Add to Home Screen; Chrome: Install app).
The private one is **mycal** (red page, amber lock) and the public busy-only one is **cal** (grey page, green dot),
so both can be installed side by side. Icon sources are in `design/`.

On iPhone, a home-screen app keeps its own cookies apart from Safari, so the first open of mycal asks for the
Cloudflare Access login again.

Edge (and other non-Safari browsers) on iPhone hand "Add to Home Screen" to iOS, which fetches the icon at
`/apple-touch-icon.png` without the Access cookie. The app serves the icons, `/favicon.ico` and the manifests without
an Access token, and the private host needs a Cloudflare Access **Bypass** for the same paths:
`/apple-touch-icon.png`, `/apple-touch-icon-precomposed.png`, `/favicon.ico`, `/icons/*`, `/manifest-private.webmanifest`.

## Develop

```sh
dotnet test
```

Tests use made-up calendars only. Never commit a real feed link: anyone with it can read that calendar.
