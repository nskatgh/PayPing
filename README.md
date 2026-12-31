# UPI Transaction Monitor

Email-derived UPI transaction monitoring for India. This repository currently contains the backend through Milestone 12, the start of Milestone 13, and the React Native app: solution skeleton, configuration, health endpoints, structured logging, CI, EF Core entities, PostgreSQL migrations, Firebase ID token validation, user provisioning, Gmail connect-session/callback, envelope encryption for refresh tokens, Gmail watch create/renew, disconnect/revoke, authenticated Pub/Sub push, durable sync jobs, Gmail History API sync, checkpoints, recovery, reconciliation, email classification, bank-specific UPI parsers, transaction/event persistence with deduplication, authenticated transaction list, detail, and dashboard summary APIs, device registration, a durable notification outbox, Worker FCM dispatch, notification preferences, account deletion, and native screens for sign-in, Gmail connect, dashboard, transactions, and settings.

The product detects transaction information from bank emails in a connected Gmail inbox. It is not a bank, payment gateway, UPI PSP, or bank-verified ledger.

The API, Worker, and PostgreSQL are hosted on the product VPS. Google Cloud project `cimmple-upi-monitor` is used for Gmail OAuth, Gmail API, Pub/Sub watch delivery, Firebase Authentication, and FCM. The public product site is `https://payping.cimmple.com`. The native app and public API use `https://api.payping.cimmple.com`. The React Native app lives in this repository under `mobile/`. The signed-in PWA lives under `web/` and is served at `https://app.payping.cimmple.com`. The marketing website stays outside this repository.

## Prerequisites

- .NET 10 SDK (`10.0.405` or another 10.0.x SDK)
- Docker Desktop, for local PostgreSQL 18
- Git

Confirm the SDK:

```powershell
dotnet --list-sdks
```

## Local PostgreSQL

From the repository root:

```powershell
docker compose -f deploy/docker/docker-compose.yml up -d
```

The compose file starts PostgreSQL 18 on port `5432` with database `upimonitor` and user `upimonitor`. The default local password is `devpassword`. Override it with the `POSTGRES_PASSWORD` environment variable if needed. Do not commit real passwords.

Set the application connection string in the current shell. Do not put production secrets in source control.

```powershell
$env:ConnectionStrings__Postgres = "Host=localhost;Port=5432;Database=upimonitor;Username=upimonitor;Password=devpassword"
```

You can also store the same value with user secrets on `UpiMonitor.Api` or `UpiMonitor.Worker`.

Gmail OAuth and watch renewal also need the client secret and a 32-byte master key. Keep both out of git:

```powershell
dotnet user-secrets set "GoogleOAuth:ClientSecret" "<oauth-client-secret>" --project src/UpiMonitor.Api
dotnet user-secrets set "TokenEncryption:MasterKey" "<base64-32-byte-key>" --project src/UpiMonitor.Api
dotnet user-secrets set "GoogleOAuth:ClientSecret" "<oauth-client-secret>" --project src/UpiMonitor.Worker
dotnet user-secrets set "TokenEncryption:MasterKey" "<base64-32-byte-key>" --project src/UpiMonitor.Worker
```

On the VPS, prefer `GoogleOAuth__ClientSecret` and `TokenEncryption__MasterKeyPath` environment variables for both API and Worker.

## Apply migrations

Install the EF Core tool once if it is not already available:

```powershell
dotnet tool restore
```

Then apply the schema:

```powershell
dotnet ef database update --project src/UpiMonitor.Infrastructure --startup-project src/UpiMonitor.Infrastructure
```

Do not use `EnsureCreated` in production paths.

## Build and test

```powershell
dotnet restore UpiMonitor.sln
dotnet build UpiMonitor.sln
dotnet test UpiMonitor.sln
```

Readiness and schema integration tests require `ConnectionStrings__Postgres` and a running PostgreSQL instance.

## Run locally

API:

```powershell
dotnet run --project src/UpiMonitor.Api
```

Worker:

```powershell
dotnet run --project src/UpiMonitor.Worker
```

Health endpoints:

- API live: `http://localhost:5080/health/live`
- API ready: `http://localhost:5080/health/ready`
- Worker live: `http://localhost:5081/health/live`
- Worker ready: `http://localhost:5081/health/ready`

`/health/live` reports process health. `/health/ready` checks PostgreSQL connectivity.

Authenticated API calls send a Firebase ID token:

```http
GET /api/v1/me
Authorization: Bearer <firebase-id-token>

DELETE /api/v1/me
Authorization: Bearer <firebase-id-token>
```

The API validates the token with the Firebase Admin SDK, derives the Firebase UID from the token, and creates the local user on first use. A client-supplied user ID is ignored. `DELETE /api/v1/me` disables the account immediately, disconnects Gmail, cancels queued notifications, and lets the Worker wipe personal data.

Gmail connection:

```http
POST /api/v1/gmail/connect-sessions
Authorization: Bearer <firebase-id-token>

GET /api/v1/gmail/connection
Authorization: Bearer <firebase-id-token>

DELETE /api/v1/gmail/connection
Authorization: Bearer <firebase-id-token>

GET /oauth/google/callback
```

The connect-session endpoint returns a Google authorization URL. The callback is unauthenticated, validates single-use OAuth state, exchanges the code on the server, and stores the refresh token with envelope encryption. After a successful callback the API starts a Gmail watch on topic `projects/cimmple-upi-monitor/topics/gmail-watch` and queues an initial sync job. Disconnect stops the watch, revokes the Google token, and clears the stored refresh token. The Worker renews watches that are due within 24 hours of expiration.

Gmail mailbox changes arrive at:

```http
POST /webhooks/google/pubsub
Authorization: Bearer <pubsub-oidc-token>
```

The webhook validates the Pub/Sub OIDC token, treats the notification as a change signal, and durably enqueues a sync job. History fetch is not done inside the webhook request.

Authenticated transaction reads:

```http
GET /api/v1/transactions
Authorization: Bearer <firebase-id-token>

GET /api/v1/transactions/{id}
Authorization: Bearer <firebase-id-token>

GET /api/v1/dashboard/summary
Authorization: Bearer <firebase-id-token>
```

The list is newest first, uses cursor pagination, and can filter by date range, credit/debit, status, bank, and search text. Detail includes linked events. Each response is scoped to the Firebase user from the token. Provenance is labeled as detected from bank email. Dashboard totals are detected/imported amounts, not account balances.

Device registration:

```http
POST /api/v1/devices
Authorization: Bearer <firebase-id-token>

DELETE /api/v1/devices/{id}
Authorization: Bearer <firebase-id-token>
```

The register endpoint stores an FCM token for the authenticated user. Lock-screen notification text stays minimal and does not include UPI IDs or full account numbers. The Worker writes a notification outbox row in the same database transaction as each persisted event, then sends FCM asynchronously with retry. Invalid tokens are deactivated.

Notification preferences:

```http
GET /api/v1/notification-preferences
Authorization: Bearer <firebase-id-token>

PUT /api/v1/notification-preferences
Authorization: Bearer <firebase-id-token>
```

Users can turn credit, debit, and status-update notifications on or off. Disabled categories are not sent.

The React Native app in `mobile/` signs in with Firebase Google authentication, sends the Firebase ID token to the API, opens Gmail connect in the system browser, and registers an FCM token after sign-in. See `mobile/README.md` for local run steps. Keep `google-services.json` and `GoogleService-Info.plist` out of git.

The PWA in `web/` uses the same API and Firebase project. It signs in with the Firebase JS SDK, connects Gmail through the backend OAuth flow, and can register a web FCM token after the user grants notification permission. See `web/README.md` for local run steps.

The Worker claims due sync jobs, reads Gmail history from the last committed checkpoint, stores message metadata in `ingested_messages`, and advances `last_history_id` only after those rows are persisted. If Gmail returns 404 for an expired history ID, the Worker runs a bounded lookback recovery and then stores the mailbox profile history ID. Periodic reconciliation requeues connected accounts whose last successful sync is stale. After ingest, the Worker fetches message bodies only for parsing, classifies candidate bank mail, and runs HDFC, ICICI, and SBI adapters. Full bodies are not stored. High- and medium-confidence parsed events are stored as transactions and append-only events. Duplicate Gmail messages and matching UTR references do not create duplicate payments.

## Current scope

Included:

- Modular monolith projects and dependency rules from `specs.md`
- PostgreSQL/EF Core registration and the Milestone 2 domain schema
- Initial migration for users, Gmail accounts, ingested messages, transactions, events, devices, outbox, and supporting tables
- Firebase ID token validation and `GET /api/v1/me` user provisioning
- Gmail OAuth connect-session, callback, connection status, and encrypted refresh-token storage
- Gmail watch create/renew, disconnect/revoke, and Worker watch renewal
- Authenticated Pub/Sub webhook and durable sync-job enqueue
- Worker history sync, checkpoints, expired-history recovery, and reconciliation
- Email classification and HDFC, ICICI, and SBI UPI parser adapters
- Transaction and event persistence with UTR and source-message deduplication
- Authenticated transaction list, detail, and dashboard summary APIs
- Device registration, notification outbox, and Worker FCM dispatch
- Notification preference APIs and Settings toggles
- Account deletion request, queued-notification cancel, and Worker personal-data wipe
- React Native screens for sign-in, Gmail connect, dashboard, transactions, settings, and notification tap
- PWA screens for the same signed-in flows, plus CORS for `https://app.payping.cimmple.com` and web device registration
- Configuration for Firebase project `cimmple-upi-monitor` and the Google OAuth Web client ID
- Structured JSON logging with sensitive-data redaction
- Correlation IDs and ProblemDetails
- GitHub Actions CI with a PostgreSQL service
- The same GitHub Actions workflow builds once, then deploys changed API and Worker files to the Windows VPS after `main` builds pass

Not included yet:

- Remaining Milestone 13 work: observability, backups/restore, and security review
- iOS build, APNs, Google OAuth verification, and store release

## External setup

Local development needs the prerequisites above and a migrated PostgreSQL database. Complete the Google Cloud, Firebase, and OAuth steps before later identity and Gmail milestones. Keep development, staging, and production credentials isolated.

The current Google Cloud project name/ID is `cimmple-upi-monitor`. Confirm the exact project ID in the console if the display name differs. Gmail `users.watch` requires this same project to own both the OAuth client and the Pub/Sub topic.

### VPS

1. Keep the React Native builds, ASP.NET Core API, Worker, and PostgreSQL on the VPS.
2. Create DNS for `api.payping.cimmple.com`, terminate TLS, and reverse-proxy to the API. Expose `https://api.payping.cimmple.com/api/v1`, `https://api.payping.cimmple.com/oauth/google/callback`, and `https://api.payping.cimmple.com/webhooks/google/pubsub`. Keep `https://payping.cimmple.com` as the website. Serve the PWA from `https://app.payping.cimmple.com`.
3. Store the PostgreSQL connection string, OAuth client secret, envelope-encryption master key, and any Google credential files on the VPS outside git, with restricted permissions.
4. Enable PostgreSQL backups before production. Prefer a private database listen address; do not expose Postgres to the public internet.
5. Use systemd, Docker Compose, or an equivalent process manager so API and Worker restart on failure. Both hosts already expose HTTP health endpoints.

### Google Cloud

1. Use project `cimmple-upi-monitor` and attach billing if it is not already attached.
2. Enable Gmail API, Pub/Sub, IAM, Cloud Logging, and Cloud Monitoring. Cloud Run, Cloud SQL, Cloud KMS, Secret Manager, Cloud Scheduler, Cloud Tasks, and Artifact Registry are not required for VPS hosting.
3. Create a Pub/Sub topic `gmail-watch` and a push subscription to `https://api.payping.cimmple.com/webhooks/google/pubsub`. Grant `roles/pubsub.publisher` on that topic to `gmail-api-push@system.gserviceaccount.com`. Enable authenticated push and set the OIDC audience to `https://api.payping.cimmple.com`.
4. If the VPS cannot use Google Application Default Credentials, create a narrowly scoped service account for Pub/Sub push verification and Firebase Admin. Keep the key file on the server only. Do not commit it.

### Firebase

1. Add Firebase to `cimmple-upi-monitor`, or create a dedicated Firebase project and keep environments isolated.
2. Enable Authentication and the sign-in providers the mobile app will use. Backend identity comes from Firebase ID tokens. Gmail OAuth remains a separate flow.
3. Enable Cloud Messaging. For iOS, upload the APNs authentication key in Firebase project settings.
4. Register Android and iOS apps when the React Native milestone starts. Keep `google-services.json` and `GoogleService-Info.plist` out of source control if they contain environment-specific values.
5. Grant the VPS API and Worker processes permission to verify tokens and send FCM. ID token verification needs `Firebase:ProjectId`. Firebase Admin also requires a credential object at startup; the API uses Application Default Credentials when present. Prefer ADC when the VPS can provide it; otherwise keep a server-side Admin SDK key outside git. FCM and revoked-token checks need those credentials.
6. Do not send transaction payloads to Analytics or Crashlytics.

### Google OAuth and Gmail

1. Configure the OAuth consent screen with the app name, support email `contact@cimmple.com`, authorized domain `cimmple.com`, home page `https://payping.cimmple.com`, privacy policy `https://payping.cimmple.com/privacy-policy/`, and terms `https://payping.cimmple.com/terms-of-service/`. Keep publishing status at Testing.
2. Add only `https://www.googleapis.com/auth/gmail.readonly`. This is a restricted scope.
3. Create a **Web application** OAuth client. The redirect URI must exactly match `https://api.payping.cimmple.com/oauth/google/callback`, plus `http://localhost:5080/oauth/google/callback` for development.
4. Store the client ID in configuration and the client secret on the VPS outside git.
5. Start Google verification immediately: brand verification, demo video, privacy policy, data-flow diagram, and the restricted-scope security assessment if Gmail data is stored or processed on servers. Unverified apps remain limited to test users.
6. Add test users while the app is in Testing.
7. Review the Google API Services User Data Policy and Limited Use requirements before connecting real mailboxes.

Start OAuth verification early. Restricted Gmail access can take longer than the application build.
