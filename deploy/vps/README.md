# VPS deployment notes

API, Worker, and PostgreSQL run on the product VPS. Google Cloud project `cimmple-upi-monitor` is used only for Gmail OAuth, Gmail API, Pub/Sub watch delivery, Firebase Authentication, and FCM.

Public hosts:

- Website: `https://payping.cimmple.com`
- API: `https://api.payping.cimmple.com`

The native app calls the API host. Google OAuth and Pub/Sub also use the API host:

- `https://api.payping.cimmple.com/oauth/google/callback`
- `https://api.payping.cimmple.com/webhooks/google/pubsub`
- `https://api.payping.cimmple.com/api/v1`

## Create the API hostname

`api.payping.cimmple.com` does not exist yet. `cimmple.com` DNS is served by `ns1.mydnsservice.com`.

1. In the DNS panel for `cimmple.com`, create:

```text
Type: A
Name: api.payping
Value: <VPS public IPv4>
TTL: 300 or the provider default
```

Add an AAAA record too if the VPS has public IPv6.

2. Wait until this resolves to the VPS:

```powershell
nslookup api.payping.cimmple.com
```

3. Issue a TLS certificate for `api.payping.cimmple.com`.
4. Install `deploy/vps/nginx-api.payping.cimmple.com.conf`, or an equivalent reverse proxy, and forward HTTPS to the API on `127.0.0.1:5080`.
5. Run the API with `ASPNETCORE_ENVIRONMENT=Production` so it loads `appsettings.Production.json`.
6. Confirm:

```text
https://api.payping.cimmple.com/health/live
https://api.payping.cimmple.com/health/ready
```

Do not point the native app, OAuth callback, or Pub/Sub push at `https://payping.cimmple.com`. That host is the website.

## Other VPS rules

- Apply EF Core migrations; do not use `EnsureCreated`.
- Keep PostgreSQL off the public internet.
- Keep Worker health on a private port. Do not publish `5081`.
- Store the database connection string, OAuth client secret, envelope-encryption master key, and any Google credential files outside git.
