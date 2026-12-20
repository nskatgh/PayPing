# UPI Transaction Monitor

Email-derived UPI transaction monitoring for India. This repository currently contains the Milestone 1 backend foundation: solution skeleton, configuration, health endpoints, structured logging, and CI.

The product detects transaction information from bank emails in a connected Gmail inbox. It is not a bank, payment gateway, UPI PSP, or bank-verified ledger.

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

## Build and test

```powershell
dotnet restore UpiMonitor.sln
dotnet build UpiMonitor.sln
dotnet test UpiMonitor.sln
```

Readiness integration tests require `ConnectionStrings__Postgres` and a running PostgreSQL instance.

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

## Milestone 1 scope

Included:

- Modular monolith projects and dependency rules from `specs.md`
- PostgreSQL/EF Core registration with an empty `AppDbContext`
- Configuration placeholders for later Firebase, Google OAuth, and Gmail settings
- Structured JSON logging with sensitive-data redaction
- Correlation IDs and ProblemDetails
- GitHub Actions CI with a PostgreSQL service

Not included yet:

- Domain schema and migrations
- Firebase authentication
- Gmail OAuth, watch, Pub/Sub, KMS
- Parsers and bank adapters
- React Native app
- Cloud Run / Terraform deployment

## External setup

Milestone 1 only needs the local prerequisites above. Complete the Google Cloud, Firebase, and OAuth steps before later identity and Gmail milestones. Use separate projects for development, staging, and production.

### Google Cloud

1. Create a Google Cloud project, attach billing, and record the project ID. Gmail `users.watch` later requires this same project to own both the OAuth client and the Pub/Sub topic.
2. Enable Cloud Run, Cloud SQL Admin, Secret Manager, Cloud KMS, Pub/Sub, Cloud Scheduler, Cloud Tasks, Artifact Registry, Gmail API, IAM, Cloud Logging, and Cloud Monitoring.
3. Create a Cloud SQL PostgreSQL 18 instance. Prefer an India region such as `asia-south1` if residency requires it. Enable automated backups and point-in-time recovery before production. Plan Cloud Run connectivity with the Cloud SQL connector or private IP.
4. Create service accounts `upimonitor-api` and `upimonitor-worker`. Use Cloud Run service identity and Application Default Credentials. Do not create or commit JSON keys.
5. Create a KMS key ring and symmetric key for OAuth refresh-token envelope encryption. Grant encrypt/decrypt only to the API and Worker service accounts.
6. Store the database connection string and OAuth client secret in Secret Manager. Grant accessor roles only to the runtime service accounts.
7. Create Pub/Sub topic `gmail-watch` and a push subscription to the future API URL `/webhooks/google/pubsub`. Grant `roles/pubsub.publisher` on that topic to `gmail-api-push@system.gserviceaccount.com`. Enable authenticated push and set the audience to the Cloud Run service URL.
8. Create Cloud Scheduler jobs later for watch renewal, reconciliation, and retention.
9. Create Artifact Registry repositories when container deployment starts.

### Firebase

1. Add Firebase to the environment Google Cloud project, or create a dedicated Firebase project and keep environments isolated.
2. Enable Authentication and the sign-in providers the mobile app will use. Backend identity comes from Firebase ID tokens. Gmail OAuth remains a separate flow.
3. Enable Cloud Messaging. For iOS, upload the APNs authentication key in Firebase project settings.
4. Register Android and iOS apps when the React Native milestone starts. Keep `google-services.json` and `GoogleService-Info.plist` out of source control if they contain environment-specific values.
5. Grant the API and Worker runtime identities permission to verify tokens and send FCM. Prefer ADC over a downloaded Admin SDK JSON key.
6. Do not send transaction payloads to Analytics or Crashlytics.

### Google OAuth and Gmail

1. Configure the OAuth consent screen with the app name, support email, authorized domains, privacy policy URL, and terms URL.
2. Add only `https://www.googleapis.com/auth/gmail.readonly`. This is a restricted scope.
3. Create a **Web application** OAuth client. The redirect URI must exactly match the backend callback, later `https://<api-host>/oauth/google/callback`, plus a localhost URI for development.
4. Store the client ID in configuration and the client secret in Secret Manager.
5. Start Google verification immediately: brand verification, demo video, privacy policy, data-flow diagram, and the restricted-scope security assessment if Gmail data is stored or processed on servers. Unverified apps remain limited to test users.
6. Add test users while the app is in Testing.
7. Review the Google API Services User Data Policy and Limited Use requirements before connecting real mailboxes.

Start OAuth verification early. Restricted Gmail access can take longer than the application build.
