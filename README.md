# n20-calendar

A private, view-only calendar that merges several calendars (Outlook.com, iCloud, Microsoft 365)
into one week view, for the n20 homelab. Each event shows only its time and title.

- .NET 10, Blazor static server rendering (no circuit, no custom JavaScript)
- Feeds are secret ICS links, passed in from a Kubernetes Secret; nothing is stored
- Behind Cloudflare Access: every request needs a valid `Cf-Access-Jwt-Assertion`
- Container image `ghcr.io/n20amaral/n20-calendar`, Helm chart `oci://ghcr.io/n20amaral/charts/n20-calendar`

## Develop

```sh
dotnet test
```

Tests use made-up calendars only. Never commit a real feed link: anyone with it can read that calendar.
