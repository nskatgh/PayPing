# VPS deployment notes

API, Worker, and PostgreSQL run on the product VPS. Google Cloud project `cimmple-upi-monitor` is used only for Gmail OAuth, Gmail API, Pub/Sub watch delivery, Firebase Authentication, and FCM.

Public hosts:

- Website: `https://payping.cimmple.com`
- PWA: `https://app.payping.cimmple.com`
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

Do not point the native app, OAuth callback, or Pub/Sub push at `https://payping.cimmple.com`. That host is the website. Serve the PWA from `https://app.payping.cimmple.com` using `deploy/vps/nginx-app.payping.cimmple.com.conf` or an equivalent static SPA host.

## GitHub Actions FTP deploy

The `ci` workflow builds and tests every push. On `main`, the same build job publishes the API and Worker once, then the deploy job uploads only files whose SHA-256 hash changed. API and Worker are deployed together from those artifacts.

| App | FTP user | Remote folder |
| --- | --- | --- |
| API | `payping` | FTP home for that user |
| Worker | `workerpayping` | FTP home for that user |

Host: `108.181.155.217`

Required GitHub repository secrets:

- `VPS_FTP_API_PASSWORD`
- `VPS_FTP_WORKER_PASSWORD`

The workflow leaves the existing server `web.config` files in place so IIS environment variables stay on the VPS. It also leaves `logs/` and `migrate-initial.sql` untouched. Apply EF Core migrations separately; this FTP deploy copies application files only. The account-deletion and notification-preference release needs the `AddNotificationPreferences` migration applied on the VPS database before or with that deploy.

Worker stays private. It runs as the Windows scheduled task `PayPing Background Worker`. GitHub Actions cannot run PowerShell on the VPS, so a local watcher task stops and starts that Worker around the FTP upload.

Install the watcher once on the VPS. The Worker task starts `C:\PayPingSecrets\Start-PayPingWorker.ps1` and may have an empty WorkingDirectory. Find the folder that contains `UpiMonitor.Worker.dll`:

```powershell
Get-ChildItem -Path C:\ -Filter UpiMonitor.Worker.dll -Recurse -ErrorAction SilentlyContinue | Select-Object FullName
```

Then run the installer from the folder that contains the two `.ps1` files:

```powershell
powershell -ExecutionPolicy Bypass -File .\Install-PayPingWorkerDeployWatcher.ps1 -WorkerFolder "<folder that contains UpiMonitor.Worker.dll>"
```

Deploy order for Worker:

1. Upload `deploy-stop-worker.flag`
2. Watcher runs `Stop-ScheduledTask -TaskName "PayPing Background Worker"` and writes `deploy-worker-stopped.flag`
3. Upload the new Worker files
4. Upload `deploy-start-worker.flag`
5. Watcher runs `Start-ScheduledTask -TaskName "PayPing Background Worker"`

After deploy, only the public API health endpoints are checked.

The first deploy writes `.deploy-manifest` on each FTP folder. Later deploys compare published file hashes with that manifest and upload only the changed files. If neither API nor Worker files changed, the VPS apps are left running.

The current FileZilla endpoint accepts plain FTP. Prefer FTPS or SSH later if the server can enable it. Uploads use passive FTP with retries because FileZilla can drop the data socket during a first full publish.

## Other VPS rules

- Apply EF Core migrations; do not use `EnsureCreated`.
- Keep PostgreSQL off the public internet.
- Keep Worker health on a private port. Do not publish `5081`.
- Store the database connection string, OAuth client secret, envelope-encryption master key, and any Google credential files outside git.
