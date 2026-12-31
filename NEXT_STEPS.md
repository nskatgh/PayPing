# UPI Transaction Monitor — Remaining work, accounts, and settings

This file is the operator checklist after the live Android private test and the start of Milestone 13. `specs.md` remains the product and engineering source of truth. The backend now has the solution skeleton, health endpoints, structured logging, CI, domain schema, PostgreSQL migrations, Firebase ID token validation, user provisioning, Gmail OAuth connect-session/callback, envelope encryption, Gmail watch create/renew, disconnect/revoke, authenticated Pub/Sub webhook, durable sync jobs, Worker history sync with checkpoints, recovery, and reconciliation, bank-specific UPI parsers, transaction/event persistence, authenticated transaction read APIs, device registration, a notification outbox, Worker FCM dispatch, notification preferences, and account deletion. The React Native app in `mobile/` has sign-in, Gmail connect, dashboard, transaction list/detail, settings, notification preferences, account deletion, and notification-tap handling. The PWA in `web/` implements the same signed-in flows for `https://app.payping.cimmple.com`.

Hosting decision: API, Worker, React Native artifacts, and PostgreSQL stay on your VPS. Google Cloud project `cimmple-upi-monitor` is used for Gmail OAuth, Gmail API, Pub/Sub watch delivery, Firebase Authentication, and FCM. Cloud Run, Cloud SQL, Cloud KMS, Secret Manager, Cloud Scheduler, Cloud Tasks, and Artifact Registry are not the hosting platform.

Use this document to:

1. Create the required accounts.
2. Configure the VPS, Google Cloud, Firebase, OAuth, Apple, and store settings.
3. Know which implementation milestones come next.

Do not put secrets, JSON keys, refresh tokens, or production passwords in git.

---

## 1. Current status

Done:

- .NET 10 backend solution skeleton
- PostgreSQL/EF Core schema and initial migration
- `/health/live` and `/health/ready` on API and Worker
- Structured JSON logging and sensitive-data redaction
- Local Docker Postgres 18 compose file
- GitHub Actions CI workflow
- Google Cloud project `cimmple-upi-monitor` created
- OAuth publishing status is **Testing**
- Public product site: `https://payping.cimmple.com`
- Privacy policy: `https://payping.cimmple.com/privacy-policy/`
- Terms of service: `https://payping.cimmple.com/terms-of-service/`
- Support email: `contact@cimmple.com`
- Public API host agreed: `https://api.payping.cimmple.com`
- PWA host agreed: `https://app.payping.cimmple.com`
- Native app location agreed: this repository, `mobile/`
- Firebase project ID: `cimmple-upi-monitor`
- Firebase Authentication enabled
- Milestone 3 Firebase ID token validation and `GET /api/v1/me`
- VPS production deploy of Milestone 3; `/api/v1/me` returns 401 without a token
- OAuth Web client ID recorded
- OAuth client secret and envelope-encryption master key exist outside git
- Gmail API, `gmail.readonly`, OAuth redirect URIs, and test users confirmed
- Milestone 4 Gmail OAuth connect-session, callback, and envelope encryption
- VPS production deploy of Milestone 4; Gmail connect-session returns 401 without a token
- Milestone 5 Gmail API watch create/renew, disconnect/revoke, and Worker watch renewal
- Pub/Sub topic `gmail-watch` created; Gmail publisher grant completed
- VPS production deploy of Milestone 5; unauthenticated `DELETE /api/v1/gmail/connection` returns 401
- Worker health confirmed on the VPS
- Pub/Sub push subscription `gmail-watch-push` created with authenticated push
- Milestone 6 authenticated Pub/Sub webhook and durable sync-job enqueue
- VPS production deploy of Milestone 6; unauthenticated `POST /webhooks/google/pubsub` returns 401
- Milestone 7 Gmail history sync worker, checkpoints, expired-history recovery, and reconciliation
- VPS production deploy of Milestone 7; Worker health confirmed
- Milestone 8 email classification and HDFC, ICICI, and SBI parser adapters
- VPS production deploy of Milestone 8; Worker health confirmed
- Milestone 9 transaction and event persistence with deduplication
- VPS production deploy of Milestone 9; Worker health confirmed
- Milestone 10 authenticated transaction list, detail, and dashboard summary APIs
- VPS production deploy of Milestone 10; unauthenticated `GET /api/v1/transactions` returns 401
- Firebase Cloud Messaging enabled on `cimmple-upi-monitor`
- Milestone 11 device registration, notification outbox, and Worker FCM dispatch
- Milestone 12 React Native screens and API integration in `mobile/`
- Android debug SHA-1 registered; live Android app signed in on device against `https://api.payping.cimmple.com`
- Live Gmail connect, Worker ingest, and SBI alert parsing confirmed on the private test mailbox
- Milestone 13 account deletion API, Worker wipe job, and Settings confirmation
- Milestone 13 notification preference APIs and Settings toggles
- Disconnect copy now states that already detected transactions stay until account deletion

Not done:

- Deploy of the deletion and notification-preference code, plus the `AddNotificationPreferences` migration on the VPS database
- Turn `Gmail:AllowForwardedBankMail` / `Gmail__AllowForwardedBankMail` off before any public launch
- Parser coverage beyond the HDFC, ICICI, and SBI templates already collected
- iOS build on a Mac, plus APNs credentials in Firebase
- Remaining Milestone 13 work: observability, backups/restore, and security review
- Google OAuth verification, Limited Use review, and DPDP/legal review
- Store listings and public launch

The Android app can be opened from `mobile/` after the Firebase config files are copied locally. Health endpoints still return JSON only.

The Google Auth Platform Audience page is in Testing. The OAuth Web client ID is recorded. Gmail API, `gmail.readonly`, redirect URIs, and test users are confirmed. Pub/Sub topic `gmail-watch` and push subscription `gmail-watch-push` are configured. `https://payping.cimmple.com` is the public product site. The native app API host is `https://api.payping.cimmple.com`. Firebase Authentication is enabled for project `cimmple-upi-monitor`. Worker is running on the VPS with the same OAuth client secret and master key as the API so watches can be renewed, history sync can run, bank emails can be parsed, and parsed events can be stored as transactions. Account deletion and notification preferences are implemented in this repository and still need deploy plus the `AddNotificationPreferences` migration. The private-test forwarded-mail flag is still on in Worker Production and must be turned off before launch.

---

## 2. Accounts you need to create

Create these with a company or product Google account if possible, not a personal throwaway account. Keep development, staging, and production isolated.

| Account | Why it is needed | Minimum action |
| --- | --- | --- |
| Google account for the product owner | Owns Cloud, Firebase, OAuth, and Gmail API setup | Use one owner account plus a backup owner |
| Google Cloud billing account | Required for Pub/Sub, Gmail API quotas that need billing, and related Google APIs | Attach billing to `cimmple-upi-monitor` if it is not already attached |
| Google Cloud project: `cimmple-upi-monitor` | Gmail OAuth, Gmail API, Pub/Sub, Firebase | Created. Confirm the exact project ID |
| Additional Google Cloud projects | Staging and production isolation before live users | Create before those environments go live |
| Firebase project linked to the Cloud project | App sign-in and push notifications | Add Firebase if it is not already linked |
| Google OAuth consent + Web client | Gmail read-only connection | Create in the same Cloud project that owns the Pub/Sub topic |
| VPS with public HTTPS | Hosts API, Worker, PostgreSQL, OAuth callback, and Pub/Sub webhook | Already planned. Record the public API hostname when it is ready |
| GitHub account and repository | Source control and CI | Initialize git and push this repo |
| Domain name | Privacy policy, terms, OAuth authorized domains, later API/app links | Register a domain you control |
| Hosting for public pages | Privacy policy and terms must be public before external OAuth users | The VPS or any HTTPS host is fine |
| Apple Developer Program | iOS app, APNs, App Store | Required before iOS push and store release |
| Google Play Console | Android store listing and release | Required before Play Store release |
| Support email inbox | OAuth consent screen, store listings, user support | Create a monitored mailbox |
| Legal/privacy reviewer | DPDP and Google Limited Use review | Engage before external users |

Optional later:

- Crash/analytics only if you decide to enable Firebase Crashlytics. Do not send transaction payloads there.
- A second Google account as Cloud/Firebase owner, so the project is not locked to one person.

You do **not** need:

- A bank API account
- A UPI PSP or payment-gateway account
- Supabase
- A Firebase database for transactions
- Cloud SQL, Cloud Run, Cloud KMS, or Secret Manager
- Service-account JSON keys committed to the repo

---

## 3. Decisions to confirm before Google and VPS setup

These do not block local Milestone 2 coding, but they do block real Google and VPS deploy setup.

| Decision | Spec default | Needed for |
| --- | --- | --- |
| Firebase sign-in providers | Firebase Authentication; exact providers not named | Choose Google, email/password, phone, or a combination |
| VPS region / data residency | Keep Postgres and app data in India if required | Confirm the VPS location with legal review |
| Public API hostname | `api.payping.cimmple.com` | Native app, PWA, OAuth callback, and Pub/Sub push. DNS record still needs to be created |
| PWA hostname | `app.payping.cimmple.com` | Signed-in browser client. Keep the marketing site on `payping.cimmple.com` |
| Product domain | `payping.cimmple.com` | Use `cimmple.com` as the authorized domain |
| Support email | `contact@cimmple.com` | Already published on the product site |
| Launch banks | 3–5 banks with verified templates | Need consented or redacted sample emails |
| Privacy policy and terms URLs | `https://payping.cimmple.com/privacy-policy/` and `https://payping.cimmple.com/terms-of-service/` | Already public. Align the privacy policy hosting description with the VPS decision before Google verification |
| One Gmail account per user | Yes for v1 | Keep this unless product owner changes it |
| Envelope-encryption master key storage | VPS file outside git | Needed before Milestone 4 |

Until those URLs and the support email exist, keep the OAuth app in **Testing** and add only named test users.

---

## 4. Local machine setup

These are required for continued backend work.

1. Install .NET 10 SDK. This machine already has `10.0.405`.
2. Keep Docker Desktop running.
3. Start local Postgres:

```powershell
docker compose -f deploy/docker/docker-compose.yml up -d
```

4. Set the local connection string in the shell. Do not commit it.

```powershell
$env:ConnectionStrings__Postgres = "Host=localhost;Port=5432;Database=upimonitor;Username=upimonitor;Password=devpassword"
```

5. Apply migrations:

```powershell
dotnet tool restore
dotnet ef database update --project src/UpiMonitor.Infrastructure --startup-project src/UpiMonitor.Infrastructure
```

6. Initialize git if you want CI to run:

```powershell
git init
git add .
git commit -m "Add Milestone 2 domain schema"
```

Then create a GitHub repository and push. GitHub Actions is already defined in `.github/workflows/ci.yml`.

Local defaults currently used by compose:

- Database: `upimonitor`
- User: `upimonitor`
- Password: `devpassword` unless `POSTGRES_PASSWORD` is set
- Port: `5432`

---

## 5. VPS setup

Do this for the host that will run API, Worker, and PostgreSQL.

1. Create DNS `A`/`AAAA` records for `api.payping.cimmple.com` pointing at the VPS. `cimmple.com` currently uses `ns1.mydnsservice.com`.
2. Terminate TLS with your reverse proxy. Use `deploy/vps/nginx-api.payping.cimmple.com.conf` or an equivalent. Forward `/api/v1`, `/oauth/google/callback`, `/webhooks/google/pubsub`, and `/health/*` to the API on `127.0.0.1:5080`.
3. Run Worker as a separate process with its health port available to the process manager.
4. Install PostgreSQL 18, or keep the current VPS Postgres if it is already 18-compatible. Create database `upimonitor` and a dedicated application user.
5. Keep Postgres off the public internet. Allow connections from the API and Worker only.
6. Enable automated backups before production.
7. Store secrets in files outside the app directory, readable only by the service user:
   - PostgreSQL connection string
   - OAuth client secret
   - Envelope-encryption master key
   - Firebase/Google credential file if ADC is unavailable
8. Apply EF Core migrations as a deploy step. Do not use `EnsureCreated`.

The application connection string shape is:

```text
Host=<vps-db-host>;Port=5432;Database=upimonitor;Username=upimonitor;Password=...
```

---

## 6. Google Cloud setup

Do this in project `cimmple-upi-monitor` unless you later split environments.

Gmail watch has a hard rule: the Pub/Sub topic project ID must exactly match the Google Cloud project that owns the OAuth client. Do not put the OAuth client in one project and the topic in another.

### 6.1 Confirm the project

1. Open [Google Cloud Console](https://console.cloud.google.com/).
2. Select `cimmple-upi-monitor`.
3. Attach the billing account if needed.
4. Record:
   - Project ID
   - Project number
   - Whether Firebase is already linked

### 6.2 Enable APIs

Enable these APIs:

- Gmail API
- Cloud Pub/Sub API
- Identity and Access Management (IAM) API
- Cloud Logging API
- Cloud Monitoring API
- Firebase Management API, if you link Firebase from Cloud Console

You do not need Cloud Run, Cloud SQL, Secret Manager, Cloud KMS, Cloud Scheduler, Cloud Tasks, or Artifact Registry for the VPS hosting plan.

Console path: **APIs & Services → Library**.

### 6.3 Runtime identities

The API and Worker run on the VPS, not as Cloud Run service identities.

If the VPS can use Application Default Credentials, prefer that. If it cannot, create narrowly scoped service accounts and keep key files on the server only:

| Service account | Used by | Later purpose |
| --- | --- | --- |
| `upimonitor-api` | VPS API | Firebase token checks, Pub/Sub webhook verification |
| `upimonitor-worker` | VPS Worker | FCM send; Gmail calls still use the user's OAuth tokens |
| `upimonitor-pubsub-push` | Pub/Sub push subscription | Authenticated push into the API webhook |

Recommended later IAM, least privilege:

- Worker: permission to send FCM, not a Gmail domain-wide key
- Gmail publisher: `roles/pubsub.publisher` on the watch topic for `gmail-api-push@system.gserviceaccount.com`

Do **not** commit JSON keys.

### 6.4 Envelope encryption and secrets

Cloud KMS and Secret Manager are not used.

1. Generate a 32-byte master key and store it on the VPS outside git.
2. Record a key version string, for example `v1`, so refresh tokens can be re-encrypted later.
3. Store the OAuth client secret in a VPS secret file.
4. Restrict file permissions to the API/Worker service user.

Refresh tokens must use envelope encryption with this master key. Never log tokens.

### 6.5 Create Pub/Sub for Gmail watch

Do this in the **same project as the OAuth client**.

1. Create topic: `gmail-watch`
2. Full topic name:

```text
projects/cimmple-upi-monitor/topics/gmail-watch
```

If the actual project ID differs from the project name, use the real ID.

3. Grant publish on that topic to:

```text
gmail-api-push@system.gserviceaccount.com
```

4. Create a push subscription, for example `gmail-watch-push`.
5. Push endpoint, after the API is publicly reachable:

```text
https://api.payping.cimmple.com/webhooks/google/pubsub
```

6. Enable authentication on the push subscription.
7. Set the OIDC audience to `https://api.payping.cimmple.com`.
8. Use service account `upimonitor-pubsub-push`.

The webhook must later validate JWT signature, issuer, audience, and expected service identity. Pub/Sub delivery is at-least-once.

For local development, a public HTTPS tunnel can stand in for the VPS hostname until the real API host exists.

### 6.6 Scheduled jobs

Replace Cloud Scheduler with VPS timers:

- Gmail watch renewal, daily
- Reconciliation sweep
- Retention/cleanup

Do not run long Gmail sync work inside the Pub/Sub HTTP request.

---

## 7. Firebase setup

Firebase is for app-user identity and push. It is not the transaction database.

### 7.1 Create or link Firebase

1. Open [Firebase Console](https://console.firebase.google.com/).
2. Add Firebase to `cimmple-upi-monitor` if it is not already linked.
3. Record the Firebase project ID. It is `cimmple-upi-monitor`. The backend config key is `Firebase:ProjectId`.

### 7.2 Authentication

1. Open **Build → Authentication → Sign-in method**.
2. Enable the providers you chose in section 3.
3. If Google sign-in is enabled for the app, that is **app login only**. It does not grant Gmail read access.
4. Add authorized domains:
   - `localhost` for development
   - `payping.cimmple.com`
   - `app.payping.cimmple.com`
5. Do not use Gmail OAuth tokens as app login credentials.

The mobile app will send a Firebase ID token to the API. The API validates that token server-side and derives the user ID from the token, never from a client-supplied user ID. `GET /api/v1/me` is the first authenticated endpoint.

### 7.3 Cloud Messaging

1. Enable Cloud Messaging.
2. Android uses FCM directly.
3. iOS requires APNs:
   - In Apple Developer, create an APNs Auth Key (`.p8`)
   - In Firebase: **Project settings → Cloud Messaging → Apple app configuration**
   - Upload the key, Key ID, and Team ID
4. Notification payloads must stay minimal. The app fetches transaction details from the authenticated API after a tap.

### 7.4 Register mobile apps

Do this when the React Native milestone starts, or earlier if you want the config files ready.

Android:

- Package name: `com.cimmple.payping`
- Download `google-services.json`
- Keep it out of git if it contains environment-specific values
- Add the debug SHA-1 and SHA-256 from `mobile/android/app/debug.keystore` (`alias androiddebugkey`) so Google Sign-In can issue an ID token. After adding fingerprints, download `google-services.json` again.

iOS:

- Bundle ID: `com.cimmple.payping`
- Download `GoogleService-Info.plist`
- Keep it out of git if it contains environment-specific values

### 7.5 Backend Firebase access

Keep any Admin SDK credential on the VPS, outside git. Do not commit a Firebase Admin SDK JSON key.

The API and Worker need permission to verify ID tokens and send FCM messages. ID token verification uses `Firebase:ProjectId` and Google public keys. Firebase Admin still requires a credential object at startup; the API uses Application Default Credentials when present. FCM send on the Worker requires ADC or a server-side Admin SDK key.

---

## 8. Google OAuth and Gmail settings

This is separate from Firebase login. The user first signs into the app, then explicitly connects Gmail.

### 8.1 Consent screen

Open **Google Cloud Console → APIs & Services → OAuth consent screen** in `cimmple-upi-monitor`.

Set:

- User type: **External**, unless this is only an internal Workspace app
- App name: product name
- User support email: monitored support mailbox
- App logo: optional for testing, required later for verification
- Application home page: `https://payping.cimmple.com`
- Privacy policy URL: `https://payping.cimmple.com/privacy-policy/`
- Terms of service URL: `https://payping.cimmple.com/terms-of-service/`
- Authorized domains: `cimmple.com`
- Developer contact email: `contact@cimmple.com`
- Publishing status: **Testing** until verification is complete. This is already set. Keep it in Testing.

Add only this scope:

```text
https://www.googleapis.com/auth/gmail.readonly
```

Do not add Gmail modify, send, or full-mail scopes.

While the app is in Testing, add every Gmail account that will connect as a **test user**. Unverified restricted-scope apps cannot be used by the general public. The Testing user cap is 100 users over the lifetime of the app.

### 8.2 OAuth client

Create **Credentials → Create credentials → OAuth client ID**.

- Application type: **Web application**
- Name: `upimonitor-dev-web` or equivalent

Authorized redirect URIs must match exactly. Add:

Development, once the API callback exists:

```text
http://localhost:5080/oauth/google/callback
```

Staging/production, after the API host exists:

```text
https://api.payping.cimmple.com/oauth/google/callback
```

Do not use an Android or iOS OAuth client for the backend code exchange. The spec requires a backend-owned authorization-code flow. The mobile app opens the system browser; it must not receive refresh tokens.

Record:

- Client ID → config `GoogleOAuth:ClientId`
- Client secret → VPS secret file, not git
- Redirect URI → config `GoogleOAuth:RedirectUri`

### 8.3 Start verification immediately

`gmail.readonly` is a restricted scope. Because the backend stores and processes Gmail-derived data, Google verification and a security assessment may be required.

Prepare:

- Public privacy policy
- Public terms
- Demo video of connect, read-only consent, transaction detection, disconnect, and delete
- Data-flow diagram
- Retention and deletion description
- Explanation that the product is email-derived, not bank-verified

Until verification is approved, only test users can connect Gmail.

Also review:

- Google API Services User Data Policy
- Limited Use requirements
- India DPDP requirements with legal counsel

---

## 9. Apple, Android, and store accounts

These are not required for the next backend milestones, but they are required before a usable mobile build and push on iOS.

### 9.1 Apple Developer Program

1. Enroll at [Apple Developer](https://developer.apple.com/).
2. Record Team ID.
3. Create an App ID / bundle ID matching the Firebase iOS app.
4. Enable Push Notifications on that App ID.
5. Create an APNs Auth Key and upload it to Firebase.
6. Later: App Store Connect listing, privacy nutrition labels, and screenshots.

### 9.2 Google Play Console

1. Create a Play Console developer account.
2. Create the Android app with the same package name registered in Firebase.
3. Complete store listing, content rating, and data-safety form.
4. Data-safety answers must match the privacy policy: Gmail read-only access, transaction data stored on your backend, disconnect and delete available.

### 9.3 React Native local tools

Needed only when mobile work starts:

- Node.js version required by the chosen React Native release
- Android Studio / Android SDK
- Xcode on a Mac for iOS builds
- JDK 17

The planned mobile stack is React Native + TypeScript, React Navigation, TanStack Query, and React Native Firebase. Gmail connect must use the system browser, not an embedded WebView.

The native app code will live in this repository under `mobile/`. Keep committing backend and app changes from this workspace. The website at `https://payping.cimmple.com` stays outside this repository.

---

## 10. Public legal and product pages

Create these before external OAuth users and store submission:

- Privacy policy
- Terms of service
- Support / report-incorrect-transaction page or email
- Plain-language explanation of Gmail access, stored fields, disconnect, and delete

The product copy must say transactions are detected from bank email. It must not say they are bank-verified.

---

## 11. Implementation order from here

Each milestone should restore, build, and pass tests before the next starts.

| Milestone | What gets built | Accounts/settings needed first |
| --- | --- | --- |
| 2 | Domain entities, EF Core schema, migrations | Local Postgres only. Done in this increment |
| 3 | Firebase ID token validation and user provisioning | Done in this increment. Firebase Auth enabled; `Firebase:ProjectId` set |
| 4 | Gmail OAuth connect-session, callback, envelope encryption | Done in this increment. OAuth Web client and VPS master key |
| 5 | Gmail API client, watch create/renew, disconnect/revoke | Done in this increment. Gmail API enabled; Pub/Sub topic in the OAuth project is required for live watch |
| 6 | Authenticated Pub/Sub webhook and durable sync jobs | Done in this increment. Push subscription `gmail-watch-push` and public API HTTPS |
| 7 | History sync worker, checkpoints, recovery, reconciliation | Worker process and Gmail API |
| 8 | Parser framework and first bank adapters | Consented/redacted sample emails for 3–5 banks |
| 9 | Transaction/event persistence and deduplication | Milestone 2 schema |
| 10 | Transaction read APIs | Authenticated API from Milestone 3 |
| 11 | Device registration, notification outbox, FCM | Firebase Messaging and APNs for iOS |
| 12 | React Native screens and API integration in `mobile/` | Done. Live Android private test against `https://api.payping.cimmple.com` |
| 13 | Deletion, disconnect hardening, observability, backups, security review | Deletion, disconnect copy, and notification preferences are in this increment. Remaining: deploy plus `AddNotificationPreferences` migration, observability, backups/restore, security review |

UI starts in Milestone 12.

---

## 12. Values to collect as you create accounts

Keep a private inventory. Do not commit secrets.

### Development

- Google Cloud project name: `Cimmple-UPI-Monitor`
- Google Cloud project ID: confirm in console; earlier value used in docs is `cimmple-upi-monitor`
- Google Cloud project number: `638299535771`
- Product site: `https://payping.cimmple.com`
- Public API hostname: `api.payping.cimmple.com`
- Firebase project ID: `cimmple-upi-monitor`
- OAuth publishing status: Testing
- OAuth client ID: `638299535771-bge3kkq935hn8ljl75oia8o0h0d6lu2t.apps.googleusercontent.com`
- OAuth client secret location: VPS secret file path
- OAuth redirect URI: `https://api.payping.cimmple.com/oauth/google/callback`
- Pub/Sub topic: `projects/PROJECT_ID/topics/gmail-watch`
- Pub/Sub push service account:
- Database host / name / user:
- Envelope-encryption key version:
- Master key file path:
- API service account or ADC method:
- Worker service account or ADC method:
- Support email: `contact@cimmple.com`
- Privacy policy URL: `https://payping.cimmple.com/privacy-policy/`
- Terms URL: `https://payping.cimmple.com/terms-of-service/`
- Android package name: `com.cimmple.payping`
- iOS bundle ID: `com.cimmple.payping`
- Apple Team ID:
- APNs Key ID:

Repeat the same inventory for staging and production. Never reuse production OAuth clients, databases, or Firebase projects in development.

---

## 13. What you can do today

If you want to unblock later milestones while coding continues:

1. Confirm billing, project ID, and whether Firebase is already linked on `cimmple-upi-monitor`.
2. Enable the APIs in section 6.2.
3. Add Firebase if needed, then enable Authentication plus Cloud Messaging.
4. On Google Auth Platform: confirm Branding uses the PayPing home, privacy, and terms URLs; add `gmail.readonly` under Data Access; create the Web client under Clients.
5. Add the Gmail accounts that will test the app as test users.
6. Create DNS and TLS for `api.payping.cimmple.com` on the VPS. Use that host for the native app, PWA API calls, OAuth callback, and Pub/Sub push. Keep `https://payping.cimmple.com` as the website. Serve the PWA from `https://app.payping.cimmple.com`.
7. Register a Firebase Web app, add `app.payping.cimmple.com` to authorized domains, and put the Web Push VAPID key in the PWA environment. Do not commit `web/.env`.
8. Before Google verification, update the privacy policy hosting description if the backend stays on the VPS rather than Azure.
9. Create the GitHub repository and push the current code.
10. Begin collecting consented or redacted sample bank emails for parser fixtures.

Do not connect real user mailboxes until OAuth state handling, token encryption, disconnect, and deletion exist, and until Google verification or test-user limits are understood.

Milestone 12 is live on Android against the VPS API. Milestone 13 has started: account deletion, disconnect explanation, and notification preferences are implemented in this repository. Next operator steps are commit/deploy that code, apply the `AddNotificationPreferences` migration on the VPS database, keep collecting redacted bank fixtures, and turn the forwarded-mail test flag off before launch. Keep `google-services.json` and `GoogleService-Info.plist` out of git. iOS still needs a Mac build and APNs. Remaining Milestone 13 work is observability, backups, and security review.
