# UPI Transaction Monitor --- Product & Engineering Specification

**Status:** Build specification v1.0\
**Product:** Consumer UPI transaction monitoring for India\
**Primary clients:** Android and iOS. A signed-in PWA is an additional client at `https://app.payping.cimmple.com`.\
**Target:** 10,000 users in year one\
**Architecture:** React Native + TypeScript, ASP.NET Core (.NET 10),
PostgreSQL on a self-hosted VPS, Gmail API, Google Cloud Pub/Sub,
Firebase Cloud Messaging\
**Hosting decision (2026-12-24):** API, Worker, React Native build
artifacts, and PostgreSQL run on the product owner's VPS. Google Cloud
project `cimmple-upi-monitor` is used for Gmail OAuth, Gmail API,
Pub/Sub watch delivery, Firebase Authentication, and FCM. Cloud Run,
Cloud SQL, Cloud KMS, Secret Manager, Cloud Scheduler, Cloud Tasks, and
Artifact Registry are not the hosting platform. The public product site
is `https://payping.cimmple.com`. The native app, OAuth callback, and
Pub/Sub webhook use `https://api.payping.cimmple.com`. The React Native
app lives in this repository under `mobile/`. The PWA lives under `web/`
and is served at `https://app.payping.cimmple.com`. The public website
remains outside this repository.\
**Document purpose:** This file is the implementation source of truth
for Cursor. Where a decision is not yet confirmed, this specification
states a default and marks it as an assumption rather than silently
inventing a requirement.

------------------------------------------------------------------------

## 1. Product summary

Build a mobile app that helps an individual monitor UPI-related bank
transaction notifications received in their Gmail inbox. After the user
explicitly connects a Google account and grants Gmail read-only access,
the backend detects relevant bank emails, extracts transaction
information, stores normalized transaction events, and sends push
notifications to the user's registered devices.

The product is an **email-derived transaction monitor**. It is not a
bank, payment gateway, UPI PSP, account aggregator, or authoritative
real-time bank ledger. Email can be delayed, absent, duplicated,
spoofed, incomplete, or corrected later. The app must never describe an
email-derived event as bank-verified or guaranteed.

### 1.1 Core user value

-   Consolidate supported UPI transaction alerts from a user's Gmail
    inbox.
-   Notify the user about detected credits, debits, failed transactions,
    refunds, and reversals.
-   Show transaction history and status changes in one place.
-   Explain the source and confidence of extracted information.
-   Let the user disconnect Gmail and delete their data.

### 1.2 Non-goals for v1

-   Initiating UPI payments or moving money.
-   Confirming merchant payment settlement.
-   Reading SMS, call logs, or other private device content.
-   Direct integration with every Indian bank.
-   Claiming complete coverage of all banks or all email formats.
-   Using Gmail email content as an identity-verification mechanism.
-   Providing financial advice, credit scoring, fraud guarantees, or
    dispute resolution.
-   Account Aggregator integration in the first release.
-   Admin portal beyond internal operational tooling. The signed-in PWA is a user client, not an admin console.
-   AI/LLM processing of every email. Deterministic parsing is the
    default.

------------------------------------------------------------------------

## 2. Product decisions and assumptions

These defaults are approved for implementation unless the product owner
changes them.

  --------------------------------------------------------------------------------------
  Area                                v1 decision
  ----------------------------------- --------------------------------------------------
  Users                               Individual consumers

  Mobile                              React Native + TypeScript; Android and iOS

  Backend                             ASP.NET Core Web API on .NET 10 LTS

  Database                            PostgreSQL on the product VPS

  ORM                                 Entity Framework Core + Npgsql

  Authentication                      Firebase Authentication for app-user identity

  Gmail authorization                 Separate Google OAuth authorization-code flow for
                                      Gmail read-only access

  Gmail scope                         `https://www.googleapis.com/auth/gmail.readonly`
                                      only

  Gmail ingestion                     Gmail API + Gmail Watch + Pub/Sub + History API

  Push                                Firebase Cloud Messaging; APNs configured for iOS

  Background work                     Separate .NET Worker service on the VPS

  Queue                               Pub/Sub for Gmail change notifications; durable
                                      PostgreSQL outbox/jobs for controlled work/retries

  Secrets                             VPS secret store outside git; envelope encryption
                                      for OAuth refresh tokens using a VPS master key

  Hosting                             Self-hosted VPS for API, Worker, and PostgreSQL.
                                      Google Cloud project `cimmple-upi-monitor` for
                                      Gmail OAuth/API, Pub/Sub, Firebase Auth, and FCM.
                                      Website: `https://payping.cimmple.com`.
                                      API: `https://api.payping.cimmple.com`

  Initial bank coverage               Start with 3--5 banks that have verified email
                                      templates; architecture supports expansion

  Target scale                        10,000 users in year one

  Initial sync                        Last 30 days of relevant Gmail messages,
                                      configurable

  Data model                          Transaction aggregate plus append-only transaction
                                      events

  Source of truth                     PostgreSQL; Firebase is not the financial
                                      transaction database

  Notifications                       Push payload contains minimal information; app
                                      fetches details through authenticated API
  --------------------------------------------------------------------------------------

**Important:** "All Indian banks" is a long-term coverage ambition, not
a v1 acceptance criterion. Do not claim universal support. Each
bank/template must pass fixture-based validation before being marked
supported.

### 2.1 Product questions intentionally deferred

These do not block the architecture or first implementation: - Pricing
and monetization. - Whether the app supports multiple Gmail accounts per
user. **Default v1: one connected Gmail account per app user**, while
schema should not make future multi-account support difficult. - Exact
retention duration for raw email-derived content. **Default: retain only
the minimum fields needed; delete raw bodies after parsing unless a
specific operational/legal requirement is approved.** - Final
supported-bank launch list. Select based on access to legitimate,
redacted sample emails and validation. - Web client: the PWA in `web/`
is the signed-in browser client. The marketing site stays separate.

------------------------------------------------------------------------

## 3. User journeys

### 3.1 Sign up and first launch

1.  User installs and opens the app.
2.  User signs in using Firebase Authentication.
3.  App explains what Gmail data is accessed, why it is accessed, what
    is stored, and how to disconnect/delete data.
4.  User taps **Connect Gmail**.
5.  App opens the system browser for Google OAuth. Do not use an
    embedded WebView.
6.  User grants the minimum Gmail read-only scope.
7.  Backend validates OAuth state, exchanges the authorization code,
    retrieves the granted scope, and securely stores the refresh token.
8.  Backend creates a Gmail watch and queues initial sync.
9.  App shows connection and sync status.
10. User may use the app while the initial sync runs.

### 3.2 Transaction detection

1.  Gmail sends a Pub/Sub notification that a mailbox history ID has
    changed.
2.  Backend authenticates and validates the Pub/Sub push request.
3.  Backend durably records/queues the notification and acknowledges
    only after durable acceptance.
4.  Worker loads the Gmail account and uses Gmail History API to
    retrieve changes since the last successfully committed history
    checkpoint.
5.  Worker fetches relevant messages, classifies them, and runs the
    appropriate parser.
6.  Worker stores source-message metadata and normalized transaction
    events idempotently.
7.  Worker updates or creates the transaction aggregate.
8.  A notification-outbox record is committed in the same database
    transaction.
9.  Notification worker sends FCM push to active devices.
10. App opens the transaction detail screen after the user taps the
    notification.

### 3.3 Disconnect Gmail

1.  User selects Disconnect.
2.  Backend marks the Gmail connection disconnected and prevents further
    processing.
3.  Backend attempts Google token revocation.
4.  Backend stops/clears watch state and cancels pending work where
    possible.
5.  User's stored Gmail tokens are deleted after revocation handling.
6.  App clearly explains what happens to already imported transaction
    data and provides a separate delete-data action if not included in
    disconnect.
7.  A disconnected account must never be silently reconnected.

### 3.4 Delete account and data

1.  User requests account deletion and confirms.
2.  Backend disables the account immediately and invalidates active
    sessions where supported.
3.  Gmail token revocation is attempted.
4.  Personal data, devices, Gmail connection, transaction data, and
    queued notifications are deleted or scheduled for deletion according
    to the approved retention/legal policy.
5.  Deletion job is auditable without retaining the deleted personal
    data.
6.  No queued push should disclose transaction details after deletion.

------------------------------------------------------------------------

## 4. Functional requirements

Priority definitions: **P0** = required for first usable release; **P1**
= important; **P2** = later.

### 4.1 Identity and authentication

-   **FR-AUTH-001 (P0):** Authenticate app users with Firebase
    Authentication.
-   **FR-AUTH-002 (P0):** ASP.NET Core validates Firebase ID tokens
    server-side using the supported Firebase Admin/.NET verification
    approach.
-   **FR-AUTH-003 (P0):** Derive user identity from the validated token.
    Never trust a user ID supplied in request body/query as
    authorization.
-   **FR-AUTH-004 (P0):** Enforce ownership checks for every user-owned
    resource.
-   **FR-AUTH-005 (P1):** Support account deletion and session
    invalidation.
-   **FR-AUTH-006 (P0):** Never use Gmail OAuth tokens as app login
    credentials.

### 4.2 Gmail connection

-   **FR-GMAIL-001 (P0):** Request only Gmail read-only scope.
-   **FR-GMAIL-002 (P0):** Use OAuth authorization-code flow with secure
    state validation and exact redirect URI matching.
-   **FR-GMAIL-003 (P0):** Use system browser / platform-supported auth
    session, not embedded WebView.
-   **FR-GMAIL-004 (P0):** Exchange authorization code on the backend.
-   **FR-GMAIL-005 (P0):** Encrypt refresh tokens using envelope
    encryption backed by a VPS-held master key. Never log tokens.
-   **FR-GMAIL-006 (P0):** Persist granted scopes, connection status,
    token metadata, watch expiration, and history checkpoint.
-   **FR-GMAIL-007 (P0):** Support disconnect and best-effort Google
    token revocation.
-   **FR-GMAIL-008 (P0):** Detect revoked/expired credentials and ask
    the user to reconnect.
-   **FR-GMAIL-009 (P0):** Support initial sync with a configurable
    30-day lookback.
-   **FR-GMAIL-010 (P0):** Do not download attachments in v1.
-   **FR-GMAIL-011 (P1):** Allow user-triggered manual resync with rate
    limits and status feedback.
-   **FR-GMAIL-012 (P0):** Ask the user to choose the Gmail account to
    connect. The mailbox may match the PayPing sign-in account or be a
    different Gmail account. Do not silently reuse the sign-in account.

### 4.3 Gmail ingestion

-   **FR-INGEST-001 (P0):** Create Gmail Watch for connected accounts
    and relevant mailbox labels.
-   **FR-INGEST-002 (P0):** Renew watches daily; Gmail watch expiration
    must be monitored.
-   **FR-INGEST-003 (P0):** Accept Pub/Sub push notifications through an
    authenticated endpoint.
-   **FR-INGEST-004 (P0):** Treat Pub/Sub notifications as change
    signals, not as message content.
-   **FR-INGEST-005 (P0):** Use Gmail History API to enumerate mailbox
    changes.
-   **FR-INGEST-006 (P0):** Handle pagination completely.
-   **FR-INGEST-007 (P0):** Handle duplicate and out-of-order Pub/Sub
    notifications idempotently.
-   **FR-INGEST-008 (P0):** Commit a new history checkpoint only after
    all changes through that checkpoint have been durably processed or
    durably queued.
-   **FR-INGEST-009 (P0):** If a history ID is no longer valid
    (e.g. Gmail returns 404), initiate a controlled recovery/full sync
    rather than silently skipping data.
-   **FR-INGEST-010 (P0):** Run periodic reconciliation to detect missed
    notifications.
-   **FR-INGEST-011 (P0):** Apply exponential backoff with jitter for
    transient Gmail/API failures.
-   **FR-INGEST-012 (P0):** Use per-account concurrency control to
    prevent overlapping syncs from corrupting checkpoints.
-   **FR-INGEST-013 (P1):** Add rate limiting and quota-aware scheduling
    per Gmail account and globally.

### 4.4 Email classification and parsing

-   **FR-PARSE-001 (P0):** Classify candidate messages before attempting
    transaction extraction.
-   **FR-PARSE-002 (P0):** Support UPI credit, UPI debit, failed
    transaction, refund, and reversal event types.
-   **FR-PARSE-003 (P0):** Use bank-specific parser adapters; do not
    rely on a single universal regex.
-   **FR-PARSE-004 (P0):** Maintain a parser registry that selects
    parser by verified sender/domain, subject/template fingerprint, and
    message characteristics.
-   **FR-PARSE-005 (P0):** Store parser name/version and extraction
    confidence for audit/debugging.
-   **FR-PARSE-006 (P0):** Unknown or low-confidence formats must be
    marked unsupported/review-needed, not guessed.
-   **FR-PARSE-007 (P0):** Normalize currency as INR and use
    decimal/numeric types, never floating-point money.
-   **FR-PARSE-008 (P0):** Parse transaction date/time with explicit
    timezone handling; store timestamps as UTC and preserve source
    timezone/offset where available.
-   **FR-PARSE-009 (P0):** Extract only fields actually present in the
    source. Do not infer missing UTR, payee, account, or status.
-   **FR-PARSE-010 (P0):** Support multiple emails/events relating to
    one underlying transaction, including pending/failed followed by
    reversal/refund where applicable.
-   **FR-PARSE-011 (P0):** Keep original source message ID and safe
    metadata for traceability.
-   **FR-PARSE-012 (P1):** Provide a controlled AI-assisted fallback for
    uncertain templates only after privacy, vendor, data-processing, and
    accuracy review. It is disabled by default in v1.
-   **FR-PARSE-013 (P0):** Store parser fixtures using redacted or
    consented sample messages.
-   **FR-PARSE-014 (P0):** Every supported parser must have positive,
    negative, and edge-case tests.

#### Canonical transaction fields

-   Internal transaction ID (UUID)
-   User ID
-   Direction: credit / debit / unknown
-   Amount: decimal, currency INR
-   Event status: success / failed / pending / reversed / refunded /
    unknown
-   Counterparty name (nullable)
-   Counterparty UPI ID (nullable; sensitive)
-   User account identifier (masked only; nullable)
-   Bank name (nullable)
-   UTR/RRN/reference (nullable)
-   Transaction timestamp (nullable if unavailable)
-   Source message received timestamp
-   Source Gmail message ID
-   Parser name and version
-   Extraction confidence
-   First detected timestamp and last updated timestamp

Do not collapse event type and transaction status into one field. A
refund/reversal is an event related to a prior transaction, not
necessarily a new independent payment.

### 4.5 Transaction history and detail

-   **FR-TXN-001 (P0):** List transactions newest first with cursor
    pagination.
-   **FR-TXN-002 (P0):** Filter by date range, credit/debit, status, and
    bank where known.
-   **FR-TXN-003 (P0):** Show amount, direction, event/transaction
    status, date, counterparty if available, bank if available, and
    source confidence/context where appropriate.
-   **FR-TXN-004 (P0):** Show linked events for refunds, reversals, and
    status changes.
-   **FR-TXN-005 (P0):** Show "Detected from bank email" or equivalent
    provenance wording.
-   **FR-TXN-006 (P0):** Never display "verified by bank" unless a
    future authoritative source actually supports that claim.
-   **FR-TXN-007 (P1):** Dashboard totals must be explicitly described
    as totals of detected/imported transactions, not guaranteed account
    balances.
-   **FR-TXN-008 (P1):** Support search by amount, counterparty, and
    reference where data exists.

### 4.6 Push notifications

-   **FR-PUSH-001 (P0):** Register device FCM token after authenticated
    sign-in.
-   **FR-PUSH-002 (P0):** Support Android FCM and iOS FCM/APNs
    configuration.
-   **FR-PUSH-003 (P0):** Use a durable notification outbox.
-   **FR-PUSH-004 (P0):** Create the notification outbox row in the same
    DB transaction as the transaction/event update.
-   **FR-PUSH-005 (P0):** Send notifications asynchronously with
    retry/backoff.
-   **FR-PUSH-006 (P0):** Remove or deactivate invalid device tokens
    after permanent FCM errors.
-   **FR-PUSH-007 (P0):** Use minimal lock-screen content. Default
    payload should avoid full UPI IDs, full account numbers, or other
    sensitive details.
-   **FR-PUSH-008 (P0):** FCM accepted delivery is not proof the user
    saw the notification.
-   **FR-PUSH-009 (P1):** User can configure notification categories and
    quiet hours.
-   **FR-PUSH-010 (P0):** Deduplicate notifications by transaction/event
    and notification type.

### 4.7 Settings and privacy

-   **FR-PRIV-001 (P0):** Show connected Gmail account and connection
    status.
-   **FR-PRIV-002 (P0):** Provide disconnect Gmail.
-   **FR-PRIV-003 (P0):** Provide account/data deletion.
-   **FR-PRIV-004 (P0):** Provide a plain-language privacy explanation
    and consent record.
-   **FR-PRIV-005 (P0):** Collect only data necessary for the product.
-   **FR-PRIV-006 (P0):** Do not store full email bodies indefinitely by
    default.
-   **FR-PRIV-007 (P0):** Do not log raw email content, tokens, UPI IDs,
    or full account identifiers.
-   **FR-PRIV-008 (P0):** Provide a support/report-incorrect-transaction
    path.
-   **FR-PRIV-009 (P1):** Provide export of user transaction data in a
    readable format.

------------------------------------------------------------------------

## 5. Non-functional requirements

### 5.1 Reliability

-   Gmail notifications are at-least-once signals; all processing must
    be idempotent.
-   Worker restarts must not lose accepted work.
-   A poison message must not block an entire account queue.
-   Use dead-letter handling and operational replay tooling.
-   Reconciliation must recover from missed Pub/Sub notifications.
-   Watch renewal failures must be visible and alertable.
-   Database backups and point-in-time recovery must be configured
    before production.

### 5.2 Performance targets

These are initial service objectives to measure in beta, not guarantees:

  -----------------------------------------------------------------------
  Metric                                                   Initial target
  ------------------------------ ----------------------------------------
  Normal-case detection-to-push                       p95 under 2 minutes
  latency                        

  Supported-template extraction                at least 95% on a curated,
  accuracy                                        representative test set

  Duplicate user notifications                                 below 0.1%

  Accepted ingestion work                                    at least 99%
  successfully processed         

  Daily Gmail watch renewal                                at least 99.9%
  success                        

  API read endpoints                   p95 under 500 ms at expected load,
                                       excluding cold starts and external
                                                             dependencies
  -----------------------------------------------------------------------

Do not claim these targets publicly until measured against production
telemetry.

### 5.3 Scale

Design for 10,000 registered users in year one, with headroom for
bursts. Do not introduce Kubernetes or distributed microservices solely
for hypothetical scale. Start with a modular monolith API and a
separately deployed worker.

### 5.4 Security

-   TLS for all network traffic.
-   Firebase ID token validation on backend.
-   Strict user/resource authorization.
-   OAuth state validation and CSRF protection.
-   Refresh-token envelope encryption using a VPS-held master key.
-   Application secrets stored on the VPS outside source control.
-   No service-account key files committed to source control.
-   VPS process identity; Google credentials kept on the server with
    restricted file permissions when a key file is required.
-   Pub/Sub push authentication and audience validation.
-   Input validation and payload size limits.
-   Rate limiting on public endpoints.
-   Dependency and container vulnerability scanning.
-   Audit logs for security-sensitive actions, without sensitive
    payloads.
-   Encrypt database storage and backups.
-   Separate production and non-production projects/credentials.
-   Principle of least privilege for service accounts and Google OAuth
    scopes.

### 5.5 Privacy and compliance

Gmail read-only scope is sensitive/restricted in Google's OAuth
ecosystem. Because the backend accesses and may store/process Gmail
data, Google verification and potentially a security assessment may
apply. Start the verification process early; it can be a launch
dependency.

The product must: - Explain Gmail access in plain language before
OAuth. - Request the narrowest scope. - Have a public privacy policy and
terms before external release. - Document data flows, subprocessors,
retention, deletion, and incident response. - Provide a user-accessible
disconnect and deletion process. - Avoid using Gmail data for
advertising or unrelated profiling. - Obtain legal review for India's
applicable privacy/data-protection requirements, including the DPDP
framework and rules in force at launch. - Review Google API Services
User Data Policy and Limited Use requirements before implementation and
release.

This specification is not legal advice. Do not assume that using Gmail
API or Firebase automatically makes the product compliant.

------------------------------------------------------------------------

## 6. System architecture

### 6.1 High-level components

``` text
React Native App
  |-- Firebase Authentication
  |-- Gmail OAuth via system browser
  |-- Authenticated HTTPS API
  |-- FCM push notifications
  |
  v
VPS: ASP.NET Core API (public HTTPS)
  |-- Firebase ID token validation
  |-- User / Gmail connection endpoints
  |-- Gmail OAuth callback
  |-- Transaction read APIs
  |-- Pub/Sub push endpoint
  |-- Device registration
  |
  +--> VPS PostgreSQL
  |      users, gmail_accounts, messages, transactions,
  |      transaction_events, devices, notification_outbox
  |
  +--> VPS secret files + envelope-encryption master key
  |
  +--> Google Cloud Pub/Sub (project cimmple-upi-monitor)
          |
          v
      VPS: .NET Worker
        |-- Gmail watch renewal
        |-- Gmail history sync
        |-- message fetch/classification/parsing
        |-- transaction persistence
        |-- notification outbox dispatch
        |
        +--> Gmail API
        +--> VPS PostgreSQL
        +--> Firebase Admin / FCM
        +--> PostgreSQL outbox / sync jobs

VPS scheduled jobs (systemd timers, cron, or equivalent)
  |-- watch renewal sweep
  |-- reconciliation sweep
  |-- cleanup/retention jobs
```

### 6.2 Deployment units

1.  `upimonitor-api`: stateless ASP.NET Core API on the VPS, behind
    public HTTPS.
2.  `upimonitor-worker`: .NET Worker process on the VPS, consuming
    durable work.
3.  `upimonitor-db`: PostgreSQL on the VPS.
4.  Pub/Sub topics/subscriptions in Google Cloud project
    `cimmple-upi-monitor` for Gmail change notifications.
5.  VPS scheduled jobs for periodic watch renewal and reconciliation.
6.  PostgreSQL outbox/jobs for delayed or retried internal work.
7.  Firebase project linked to `cimmple-upi-monitor` for
    Authentication, FCM, Analytics, and Crashlytics.

The public API host `https://api.payping.cimmple.com` must expose
`/oauth/google/callback`, `/webhooks/google/pubsub`, `/api/v1`, and the
health endpoints. The website host `https://payping.cimmple.com` remains
the public product and legal site. Gmail `users.watch` requires the
Pub/Sub topic to live in the same Google Cloud project that owns the
OAuth client.

Do not put long-running Gmail sync work inside the Pub/Sub HTTP request.
The request handler should validate and durably enqueue work, then
respond.

------------------------------------------------------------------------

## 7. Repository and backend solution structure

This repository holds the backend, the native app, and the PWA. The public
website at `https://payping.cimmple.com` stays outside this repository.

Use a modular monolith with clear dependency boundaries. The native app
talks to the API over HTTPS and does not reference backend projects.

``` text
mobile/
  React Native + TypeScript app

web/
  Vite + React + TypeScript PWA

src/
  UpiMonitor.Api/
    Controllers/
    Middleware/
    Authentication/
    Contracts/
    Program.cs

  UpiMonitor.Application/
    Abstractions/
    Auth/
    Gmail/
    Transactions/
    Devices/
    Notifications/
    Privacy/
    Common/

  UpiMonitor.Domain/
    Entities/
    Enums/
    ValueObjects/
    Events/
    Exceptions/

  UpiMonitor.Infrastructure/
    Persistence/
      AppDbContext.cs
      Configurations/
      Migrations/
    Gmail/
    GoogleOAuth/
    Security/
    Firebase/
    Messaging/
    Observability/

  UpiMonitor.Worker/
    Consumers/
    Jobs/
    Services/
    Program.cs

  UpiMonitor.Parsers/
    Abstractions/
    Classification/
    Registry/
    Common/
    Banks/
      Sbi/
      Hdfc/
      Icici/
      Axis/
      Kotak/
      Other/

tests/
  UpiMonitor.UnitTests/
  UpiMonitor.IntegrationTests/
  UpiMonitor.ParserTests/

deploy/
  docker/
  vps/
```

### 7.1 Dependency rules

-   Domain must not depend on Infrastructure, API, Firebase, Gmail SDK,
    or EF Core.
-   Application defines interfaces and use cases.
-   Infrastructure implements Application interfaces.
-   API handles transport/authentication/validation and calls
    Application.
-   Worker calls Application services; it must not duplicate business
    rules.
-   Parsers return normalized extraction results and must not write to
    the database or send notifications.
-   The `mobile/` app must not reference backend projects, store Gmail
    refresh tokens, or connect to PostgreSQL.
-   Use dependency injection; avoid service locator patterns.

### 7.2 Backend conventions

-   Nullable reference types enabled.
-   Async I/O throughout; pass `CancellationToken`.
-   Use UTC `DateTimeOffset` for persisted timestamps.
-   Use `decimal` for monetary values.
-   Use UUID identifiers.
-   Use EF Core migrations committed to source control.
-   Use structured logging with sensitive-data redaction.
-   Use `ProblemDetails` for API errors.
-   API version prefix: `/api/v1`.
-   Do not expose stack traces or provider errors to mobile clients.

------------------------------------------------------------------------

## 8. Data model

The schema below is logical guidance. Add indexes, constraints, and EF
Core configurations as implementation proceeds.

### 8.1 `users`

-   `id` UUID PK
-   `firebase_uid` text unique, not null
-   `email` text nullable
-   `created_at` timestamptz
-   `updated_at` timestamptz
-   `status` active / deletion_pending / deleted

### 8.2 `gmail_accounts`

-   `id` UUID PK
-   `user_id` UUID FK
-   `google_subject` text
-   `gmail_address` text
-   `encrypted_refresh_token` bytea
-   `token_key_version` text
-   `granted_scopes` text\[\]
-   `connection_status` connected / reconnect_required / disconnected
-   `watch_expiration_at` timestamptz nullable
-   `last_history_id` text nullable
-   `last_successful_sync_at` timestamptz nullable
-   `last_sync_status` text nullable
-   `created_at`, `updated_at`
-   Unique active Gmail connection constraint per user for v1.

Do not store access tokens longer than required. Refresh tokens must be
encrypted. Keep encryption metadata needed for key rotation.

### 8.3 `ingested_messages`

-   `id` UUID PK
-   `gmail_account_id` UUID FK
-   `gmail_message_id` text
-   `gmail_thread_id` text nullable
-   `internal_date` timestamptz nullable
-   `sender_domain` text nullable
-   `subject_fingerprint` text nullable
-   `classification` transaction / non_transaction / unknown
-   `parser_name` text nullable
-   `parser_version` text nullable
-   `processing_status` received / parsed / ignored / failed /
    review_required
-   `failure_code` text nullable
-   `processed_at` timestamptz nullable
-   `created_at`
-   Unique `(gmail_account_id, gmail_message_id)`.

Avoid storing raw body content. If temporary body persistence is
required for processing, keep it ephemeral and do not write it to logs.

### 8.4 `transactions`

-   `id` UUID PK
-   `user_id` UUID FK
-   `direction` credit / debit / unknown
-   `amount` numeric(18,2) nullable
-   `currency` char(3), default INR
-   `current_status` success / failed / pending / reversed / refunded /
    unknown
-   `counterparty_name` text nullable
-   `counterparty_upi_id_encrypted` bytea nullable (or omit if not
    essential)
-   `masked_account_identifier` text nullable
-   `bank_name` text nullable
-   `utr_reference` text nullable; consider encryption/indexing strategy
-   `transaction_at` timestamptz nullable
-   `first_detected_at` timestamptz
-   `last_updated_at` timestamptz
-   `confidence` numeric(4,3) nullable
-   `created_at`, `updated_at`

Do not assume UTR is globally unique. Use composite/conditional
deduplication logic.

### 8.5 `transaction_events`

-   `id` UUID PK
-   `transaction_id` UUID FK
-   `source_message_id` UUID FK to `ingested_messages`
-   `event_type` credit / debit / failed / pending / refund / reversal /
    status_update / unknown
-   `event_status` success / failed / pending / reversed / refunded /
    unknown
-   `amount` numeric(18,2) nullable
-   `event_at` timestamptz nullable
-   `parser_name`, `parser_version`
-   `confidence` numeric(4,3) nullable
-   `event_fingerprint` text
-   `created_at`
-   Unique constraint on a stable event fingerprint within appropriate
    account/user scope.

Events should be append-only except for narrowly defined correction
metadata. Do not overwrite the history of a transaction when a later
email changes its status.

### 8.6 `devices`

-   `id` UUID PK
-   `user_id` UUID FK
-   `platform` android / ios
-   `fcm_token` text
-   `token_hash` text unique
-   `app_version` text nullable
-   `last_seen_at` timestamptz
-   `status` active / invalid / revoked
-   `created_at`, `updated_at`

### 8.7 `notification_outbox`

-   `id` UUID PK
-   `user_id` UUID FK
-   `device_id` UUID FK nullable
-   `transaction_id` UUID FK nullable
-   `transaction_event_id` UUID FK nullable
-   `notification_type` text
-   `dedupe_key` text unique
-   `payload_version` text
-   `status` pending / processing / sent / retry / dead_letter /
    cancelled
-   `attempt_count` int
-   `next_attempt_at` timestamptz
-   `last_error_code` text nullable
-   `created_at`, `sent_at` nullable

### 8.8 Supporting tables

Add as needed: - `oauth_states` with short TTL and single-use
semantics. - `sync_jobs` for per-account sync state and leases. -
`consent_records` with policy version, timestamp, and purpose. -
`audit_events` for security-sensitive actions without sensitive
payload. - `parser_templates` / `parser_health` for supported template
inventory and metrics.

### 8.9 Deduplication strategy

Use layered deduplication: 1. Source message uniqueness: Gmail account +
Gmail message ID. 2. Event fingerprint: source message ID + parser event
identity. 3. Transaction matching: UTR/RRN where available, plus
user/account/bank context. 4. Fallback matching: amount, direction,
counterparty, and a bounded time window, but only as a cautious
candidate match.

Never merge two transactions solely because amount and date match. If
uncertain, preserve separate records or flag for review rather than
silently corrupting history.

------------------------------------------------------------------------

## 9. Gmail OAuth and API implementation

### 9.1 OAuth flow

Implement a backend-owned web-server authorization-code flow:

1.  Mobile requests a one-time connection session from API.
2.  API creates cryptographically random state, binds it to
    authenticated user, stores a short-lived single-use record, and
    returns Google authorization URL.
3.  Mobile opens URL in system browser/auth session.
4.  Google redirects to backend callback.
5.  Backend validates state, expiry, single-use status, redirect URI,
    and expected user/session binding.
6.  Backend exchanges code server-side.
7.  Backend verifies returned scopes and identity.
8.  Backend encrypts and stores refresh token.
9.  Backend redirects to an app deep link/universal link with a
    non-sensitive one-time completion code or lets app poll connection
    status.
10. App retrieves connection status from authenticated API.

Do not put access/refresh tokens in deep links, app logs, analytics, or
crash reports.

### 9.2 Gmail watch

-   Use Gmail `users.watch` for the connected mailbox.
-   Watch expiration is finite; schedule renewal daily and renew before
    expiry.
-   Store returned history ID and expiration.
-   Use Pub/Sub topic configured with the required Gmail publisher
    permissions.
-   Do not assume notifications arrive exactly once or immediately.
-   Watch should be renewed after relevant reconnect/recovery flows.

### 9.3 History processing

-   Use `users.history.list` with the last committed history ID.
-   Process every page.
-   Fetch message metadata/body only for candidate new/changed messages.
-   Handle message additions and relevant removals/label changes
    according to product needs.
-   Use per-account lock/lease.
-   Persist a durable sync job and checkpoint atomically where feasible.
-   If the history ID is expired/invalid, trigger a bounded rescan and
    reset checkpoint only after a safe recovery plan.
-   Add a periodic reconciliation scan to compensate for lost
    notifications.

### 9.4 Message retrieval and safety

-   Fetch only fields required for classification and extraction.
-   Decode Gmail MIME/base64 content safely.
-   Enforce message size limits.
-   Do not fetch attachments.
-   Treat all email content as untrusted input.
-   Validate sender domain and authentication headers where available,
    but do not treat SPF/DKIM/DMARC as proof that the transaction
    occurred.
-   Avoid rendering raw HTML from email in the app.
-   Sanitize any extracted text displayed to users.

------------------------------------------------------------------------

## 10. Parser architecture

### 10.1 Interfaces

Create parser abstractions similar to:

``` csharp
public interface ITransactionEmailParser
{
    string ParserName { get; }
    string Version { get; }

    bool CanParse(EmailMessage message);

    ParseResult Parse(EmailMessage message);
}
```

`ParseResult` should include: - Classification - Zero or more extracted
events - Warnings - Confidence - Parser name/version - Whether human
review or unsupported-format handling is required

`EmailMessage` should contain only the required normalized headers/body
text and source IDs. It must not expose OAuth credentials.

### 10.2 Parsing pipeline

1.  Normalize message headers and MIME text.
2.  Validate sender domain and basic message characteristics.
3.  Classify as likely transaction / not transaction / unknown.
4.  Select parser from registry.
5.  Extract candidate fields.
6.  Validate amount, currency, timestamps, reference, direction, and
    status.
7.  Apply confidence rules.
8.  Emit event(s), or mark review-required.
9.  Persist parser telemetry and fixture outcome without raw sensitive
    content.

### 10.3 Confidence policy

-   High confidence: required core fields and template fingerprint
    match; persist and notify.
-   Medium confidence: partial extraction; persist only if safe, show
    limited details, or require review based on missing fields.
-   Low confidence: do not notify as a transaction; mark
    unsupported/review-required.
-   Confidence score must be calibrated from test data; do not invent
    arbitrary values and present them as statistical certainty.

### 10.4 Bank support registry

For each bank/template, record: - Bank identifier/name. - Verified
sender domains. - Subject/template fingerprints. - Supported event
types. - Parser version. - Languages/variants covered. - Last fixture
validation date. - Extraction accuracy and sample count. - Known
unsupported formats. - Enabled/disabled status.

Do not enable a parser in production without representative fixtures and
regression tests.

------------------------------------------------------------------------

## 11. API specification

All endpoints are under `/api/v1`. All authenticated endpoints require a
valid Firebase ID token except the Google OAuth callback and
authenticated Pub/Sub push endpoint, which have their own verification.

### 11.1 Authentication / user

  Method   Endpoint   Purpose
  -------- ---------- -------------------------------------------
  GET      `/me`      Current user profile and product settings
  DELETE   `/me`      Request account and data deletion

User identity comes from Firebase token claims, never request-supplied
user ID.

### 11.2 Gmail

  ---------------------------------------------------------------------------
  Method                  Endpoint                    Purpose
  ----------------------- --------------------------- -----------------------
  POST                    `/gmail/connect-sessions`   Create OAuth state and
                                                      return authorization
                                                      URL

  GET                     `/oauth/google/callback`    Validate state and
                                                      complete OAuth

  GET                     `/gmail/connection`         Current Gmail
                                                      connection state

  POST                    `/gmail/sync`               Request rate-limited
                                                      manual sync

  DELETE                  `/gmail/connection`         Disconnect and revoke
                                                      Gmail connection
  ---------------------------------------------------------------------------

### 11.3 Transactions

  -----------------------------------------------------------------------
  Method                  Endpoint                Purpose
  ----------------------- ----------------------- -----------------------
  GET                     `/transactions`         Cursor-paginated
                                                  transaction list with
                                                  filters

  GET                     `/transactions/{id}`    Transaction detail and
                                                  linked events

  GET                     `/dashboard/summary`    Detected transaction
                                                  totals for a time range
  -----------------------------------------------------------------------

### 11.4 Devices and notifications

  Method   Endpoint                      Purpose
  -------- ----------------------------- ----------------------------------
  POST     `/devices`                    Register/update FCM device token
  DELETE   `/devices/{id}`               Deactivate device
  GET      `/notification-preferences`   Read notification preferences
  PUT      `/notification-preferences`   Update notification preferences

### 11.5 Internal webhook

  ---------------------------------------------------------------------------
  Method                  Endpoint                    Purpose
  ----------------------- --------------------------- -----------------------
  POST                    `/webhooks/google/pubsub`   Authenticated Pub/Sub
                                                      push endpoint

  ---------------------------------------------------------------------------

The webhook must validate Pub/Sub push authentication (JWT signature,
issuer, audience, and expected service identity), validate payload
shape, durably enqueue work, and return a success response only after
durable acceptance.

### 11.6 API behavior

-   Use cursor pagination, not large offset pagination, for transaction
    history.
-   Validate all IDs and filter bounds.
-   Enforce per-user rate limits.
-   Return consistent `ProblemDetails` errors.
-   Never expose raw provider exception messages.
-   Use idempotency keys for endpoints that create work where retry
    duplication is possible.
-   Use ETags or `updatedAt` where useful for client cache refresh.

------------------------------------------------------------------------

## 12. Mobile app specification

### 12.1 Recommended libraries

Choose compatible, actively maintained versions during project setup: -
React Native + TypeScript. - React Navigation. - TanStack Query for
server state/cache. - Zustand for small client-only state, if needed. -
Axios or fetch wrapper for API. - Firebase Auth and Firebase Messaging
React Native packages. - `react-native-keychain` for local
secrets/session material where appropriate. - React Hook Form + Zod for
forms/validation. - `date-fns` for date formatting. - `react-native-svg`
if custom charts/illustrations are required.

Avoid introducing Redux, Zustand, and another global state library
simultaneously. TanStack Query owns server state; local state should
stay local unless genuinely shared.

### 12.2 Screens

1.  **Welcome / Sign in**
    -   Firebase sign-in.
    -   Privacy and product explanation.
2.  **Connect Gmail**
    -   Explain exact scope and purpose.
    -   Connect button.
    -   Loading, success, failure, reconnect-required states.
3.  **Dashboard**
    -   Recent detected transactions.
    -   Detected credit/debit totals for selected period.
    -   Gmail connection/sync health indicator.
    -   Clear statement that figures are based on detected emails.
4.  **Transaction list**
    -   Newest first.
    -   Filters: date, credit/debit, status, bank.
    -   Empty, loading, pagination, and error states.
5.  **Transaction detail**
    -   Amount, direction, status, date.
    -   Counterparty and masked account if available.
    -   UTR/reference if available.
    -   Timeline of related events.
    -   Source/provenance label.
6.  **Settings**
    -   Gmail account/status.
    -   Disconnect Gmail.
    -   Notification preferences.
    -   Privacy policy/terms.
    -   Delete account/data.
    -   App version and support.

### 12.3 Mobile implementation rules

-   Never store Gmail refresh tokens on device.
-   Store only app session material as required by Firebase SDK/platform
    secure storage.
-   Do not log transaction payloads to analytics.
-   Register FCM token after authentication and refresh it when rotated.
-   Handle notification permission denial gracefully.
-   Handle notification tap via transaction ID and fetch current
    authenticated detail from API.
-   Do not trust the notification payload as the latest transaction
    state.
-   Support deep links only for allowlisted app routes.
-   Avoid exposing sensitive transaction data in
    screenshots/analytics/crash breadcrumbs where possible.
-   Provide accessibility labels and scalable text.

### 12.4 iOS and Android setup

-   Configure APNs credentials for FCM on iOS.
-   Configure Android notification channels and runtime notification
    permission behavior for supported Android versions.
-   Test foreground, background, terminated, denied-permission,
    token-rotation, and app-upgrade cases.
-   Use verified Universal Links/App Links for OAuth completion if deep
    linking is used.

------------------------------------------------------------------------

## 13. Notification design

Example notification copy (exact wording can be refined):

-   Credit: `UPI credit detected — ₹1,250`
-   Debit: `UPI debit detected — ₹450`
-   Failed: `UPI transaction marked failed`
-   Refund/reversal: `UPI refund or reversal detected`

Do not include full account number, full UPI ID, or unnecessary personal
data in lock-screen payload. The app should fetch current details after
authentication.

The notification must not say "Payment received" or "Payment successful"
unless the parsed source explicitly supports that status; even then,
phrase it as an email-detected event, e.g. "Bank email reports a
successful credit."

------------------------------------------------------------------------

## 14. Observability and operations

### 14.1 Metrics

Track aggregate, non-sensitive metrics: - OAuth connection
success/failure rate. - Gmail watch count, expiration, renewal
success/failure. - Pub/Sub notification count and queue age. - History
sync duration, page count, and error categories. - Gmail API quota/error
rates. - Messages classified by category. - Parser
success/unsupported/failure rates by parser version. - Extraction
completeness and fixture accuracy. - Duplicate event and duplicate
notification rates. - Outbox age, retries, and dead-letter count. - FCM
send success/failure by error class. - API latency and error rate. -
Account deletion completion time.

Do not put email addresses, UPI IDs, UTRs, message bodies, or tokens in
metric labels.

### 14.2 Alerts

Alert on: - Gmail watch renewal failure or approaching expiration. -
Pub/Sub backlog/oldest message age. - Worker crash loops. - Repeated
Gmail authentication failures. - History sync recovery spikes. - Parser
failure rate regression. - Notification outbox backlog. - FCM
credential/configuration failures. - Database CPU/storage/connection
pressure. - Backup/PITR failures. - Unusual OAuth or API error spikes.

### 14.3 Runbooks

Create runbooks for: - Google OAuth revoked credentials. - Gmail watch
expired. - Gmail history ID expired. - Pub/Sub backlog or push
authentication failure. - Parser regression / incorrect extraction. -
FCM/APNs outage or misconfiguration. - Database restore. - User data
deletion failure. - Suspected security/privacy incident.

------------------------------------------------------------------------

## 15. Testing strategy

### 15.1 Unit tests

-   Parser classification and extraction.
-   Amount parsing across Indian number formats.
-   Date/time parsing and timezone edge cases.
-   UTR/reference extraction.
-   Status/event mapping.
-   Transaction matching and deduplication.
-   Confidence rules.
-   Authorization and ownership policies.
-   Notification dedupe logic.

### 15.2 Integration tests

-   Firebase ID token validation (use test project/emulator or
    controlled test credentials).
-   OAuth state expiry, reuse, and mismatch.
-   Token encryption/decryption and key-version rotation.
-   Gmail History API pagination and checkpoint behavior.
-   Pub/Sub duplicate delivery.
-   History ID expiration/recovery.
-   Database transaction + outbox atomicity.
-   FCM invalid token handling.
-   Account disconnect during queued work.
-   Account deletion with pending notifications.

### 15.3 Parser fixtures

Maintain redacted/consented fixture cases for each enabled
bank/template: - Credit success. - Debit success. - Failed
transaction. - Refund. - Reversal. - Missing UTR. - Missing
counterparty. - Multiple amounts in body. - Amount in subject and
body. - Different date formats. - Forwarded email. - Duplicate email
delivery. - Unknown template. - Malformed/hostile HTML.

### 15.4 End-to-end tests

-   Sign up → connect Gmail → initial sync → transaction appears → push
    received.
-   New Gmail transaction email → Pub/Sub → history fetch → parser → DB
    → FCM.
-   Failed transaction followed by reversal.
-   Disconnect Gmail → no further processing.
-   Delete account → no further notifications and data deletion
    completes.

### 15.5 Load and resilience

-   Load test API and database separately from Gmail API.
-   Simulate bursts of Pub/Sub messages.
-   Test worker restarts and duplicate delivery.
-   Test backpressure and dead-letter replay.
-   Validate Gmail quota behavior and concurrency limits.
-   Test 10,000-user data volume assumptions using realistic synthetic
    data.

------------------------------------------------------------------------

## 16. CI/CD and infrastructure

### 16.1 Environments

At minimum: - Development - Staging - Production

Use separate Firebase projects, Google Cloud projects or strict
project/environment isolation, OAuth credentials, databases, Pub/Sub
topics, and secrets.

### 16.2 CI pipeline

On pull request: 1. Restore dependencies. 2. Build .NET solution. 3. Run
formatting/lint checks. 4. Run unit and parser tests. 5. Run integration
tests where infrastructure is available. 6. Build mobile TypeScript
checks and tests. 7. Run dependency/security scanning. 8. Build
container image.

On release: 1. Build immutable API and Worker artifacts or container
images. 2. Copy them to the staging VPS. 3. Apply reviewed database
migrations to staging PostgreSQL. 4. Deploy API and worker on the
staging VPS. 5. Run smoke tests. 6. Require approval for production. 7.
Deploy to the production VPS with a documented rollback path. 8. Verify
health and key metrics.

### 16.3 Infrastructure as code

Use Terraform, or an equivalent reviewed provisioning record, for Google
Cloud resources that this product still needs: - Pub/Sub
topics/subscriptions. - IAM bindings for Pub/Sub push and Gmail watch. -
Firebase project linkage and mobile app registration. - Logging and
alerts for the Google APIs that remain in use.

VPS processes, PostgreSQL, TLS certificates, secret files, and the
envelope-encryption master key are provisioned on the VPS and documented.
They are not Cloud Run, Cloud SQL, Cloud KMS, or Secret Manager
resources.

No manual-only production resources. Document any unavoidable console
setup, especially Google OAuth verification and Firebase/APNs
configuration.

### 16.4 Cost discipline

For 10,000 users, start with the existing VPS capacity and modest
PostgreSQL sizing. Avoid Kubernetes and premature microservices. Keep
Google Cloud usage limited to Gmail, Pub/Sub, Firebase, and FCM. Measure
actual Gmail message volume, database storage, worker runtime, logs, and
notification volume before scaling.

Any earlier planning estimate for managed GCP hosting was indicative only
and excluded GST, engineering, Google OAuth/security assessment, legal
work, support, VPS hosting, and other commercial costs. Recalculate
using actual region, traffic, retention, and current pricing before
committing a budget.

------------------------------------------------------------------------

## 17. Delivery plan

A realistic initial build is approximately 12--16 weeks for a small
experienced team, excluding unpredictable Google OAuth
verification/security-assessment lead time. Start compliance work
immediately; it can become the critical path.

### Sprint 0 --- Decisions and foundation (Week 1)

-   Create repositories and solution structure.
-   Provision dev/staging GCP and Firebase projects.
-   Establish CI, code style, environment configuration.
-   Draft privacy policy/data-flow inventory and begin Google OAuth
    verification preparation.
-   Confirm OAuth consent screen, authorized domains, redirect URIs, and
    Pub/Sub configuration.

### Sprint 1 --- Identity and Gmail OAuth (Weeks 2--3)

-   Firebase Auth in mobile app.
-   Backend Firebase token validation.
-   OAuth connect-session and callback.
-   State storage/validation.
-   Refresh-token envelope encryption.
-   Gmail connection status and disconnect.

### Sprint 2 --- Gmail ingestion foundation (Weeks 4--5)

-   Gmail API client.
-   Gmail Watch setup and renewal.
-   Authenticated Pub/Sub endpoint.
-   Durable sync job handling.
-   History API pagination and checkpointing.
-   Reconciliation and history-expiry recovery.

### Sprint 3 --- Parser framework and first banks (Weeks 6--7)

-   Email normalization/classification.
-   Parser registry and adapter interface.
-   Fixture harness.
-   First 3--5 verified bank/template adapters.
-   Transaction/event persistence and deduplication.

### Sprint 4 --- Mobile transaction experience (Weeks 8--9)

-   Dashboard.
-   Transaction list and detail.
-   Gmail sync/connection state.
-   Error/empty/loading states.
-   Privacy and settings screens.

### Sprint 5 --- Push notifications (Week 10)

-   Device registration/token rotation.
-   Notification outbox.
-   FCM worker.
-   Android/iOS push handling.
-   Notification preferences baseline.

### Sprint 6 --- Security and reliability (Weeks 11--12)

-   Account deletion and disconnect hardening.
-   Rate limiting and authorization review.
-   Metrics, alerts, and runbooks.
-   Parser regression suite.
-   Backups/PITR and restore test.
-   Failure and duplicate-delivery tests.

### Sprint 7 --- Closed beta and release readiness (Weeks 13--16)

-   Closed beta with consenting users.
-   Measure parser accuracy and latency.
-   Fix unsupported formats and false positives.
-   Review privacy disclosures and Google policy requirements.
-   Load/resilience testing.
-   Store listing and support process.
-   Production go/no-go review.

------------------------------------------------------------------------

## 18. Acceptance criteria for v1

The first release is not complete until all P0 criteria below pass:

1.  User can sign in with Firebase Auth.
2.  User can connect Gmail with explicit read-only consent.
3.  OAuth state and callback are secure and tested.
4.  Refresh token is encrypted with envelope encryption using a VPS-held
    master key.
5.  User can disconnect Gmail.
6.  Gmail watch is created and automatically renewed.
7.  Pub/Sub push is authenticated and durably enqueued.
8.  Gmail History API pagination and checkpoint recovery work.
9.  Duplicate Pub/Sub notifications and duplicate Gmail messages do not
    create duplicate user notifications.
10. At least three bank/template adapters pass representative fixture
    tests for the event types claimed as supported.
11. Unknown formats are not guessed or presented as confirmed
    transactions.
12. Transaction and event history is stored with provenance.
13. App shows transaction list and details from authenticated APIs.
14. FCM notifications work on supported Android and iOS configurations.
15. Notification outbox retries safely and handles invalid tokens.
16. Lock-screen payload minimizes sensitive data.
17. User can request deletion and queued notifications are
    cancelled/suppressed.
18. Logs and telemetry do not expose tokens or raw financial/email
    content.
19. Monitoring, alerting, backups, and restore procedure are in place.
20. Product copy consistently describes transactions as detected from
    email, not bank-verified.

------------------------------------------------------------------------

## 19. Risks and mitigations

  -----------------------------------------------------------------------
  Risk                    Impact                  Mitigation
  ----------------------- ----------------------- -----------------------
  Google OAuth            Launch delay            Start immediately;
  verification/security                           minimize scopes;
  assessment takes longer                         prepare policy, demo,
  than planned                                    data-flow and security
                                                  evidence

  Bank changes email      Missed/incorrect        Versioned adapters,
  templates               extraction              fixture suite, parser
                                                  health metrics, safe
                                                  unknown handling

  Gmail notification      Late/missing alerts     History API, durable
  delay or loss                                   queue, daily
                                                  reconciliation, watch
                                                  renewal

  Email is spoofed or     False transaction claim Sender/authentication
  misleading                                      checks, provenance
                                                  language, no
                                                  bank-verification
                                                  claims

  Gmail access is revoked Monitoring stops        Detect auth errors,
                                                  notify user to
                                                  reconnect, preserve
                                                  safe state

  Duplicate events        Duplicate               Idempotency keys,
                          transactions/alerts     source message
                                                  uniqueness, event
                                                  fingerprints

  Refund/reversal linked  Incorrect transaction   Event-centric model and
  incorrectly             history                 conservative matching

  Sensitive data exposure User harm and           Minimize storage,
                          regulatory risk         encryption, strict
                                                  access, redacted logs,
                                                  deletion controls

  FCM/APNs configuration  Missing push            Device health metrics,
  issues                  notifications           integration tests,
                                                  in-app transaction
                                                  history remains
                                                  available

  Universal bank coverage Product trust damage    Explicit supported-bank
  expectation                                     list and transparent
                                                  unsupported-format
                                                  handling
  -----------------------------------------------------------------------

------------------------------------------------------------------------

## 20. Engineering guardrails for Cursor

When generating code, follow these rules:

1.  Implement the architecture in small, compiling increments. Do not
    generate the entire system in one pass.
2.  Do not invent Google API SDK method names. Verify the installed
    package version and compile against it.
3.  Do not use `GoogleWebAuthorizationBroker` with an in-memory
    credential store as the production web-server OAuth flow. Implement
    explicit server-side authorization-code exchange and persistent
    encrypted token storage.
4.  Do not put Gmail refresh tokens in React Native.
5.  Do not use Firebase as the transaction database.
6.  Do not add Supabase unless a later decision explicitly replaces
    the VPS PostgreSQL database after a documented security, residency,
    backup, and cost review.
7.  Do not use a universal regex parser for all banks.
8.  Do not use `double`/floating-point for money.
9.  Do not overwrite event history when a refund/reversal/status email
    arrives.
10. Do not advance Gmail history checkpoint before durable
    processing/queue acceptance.
11. Do not assume Pub/Sub delivery is exactly once.
12. Do not send FCM inside the database transaction.
13. Do not include sensitive financial details in logs, analytics, or
    default lock-screen notifications.
14. Do not trust client-provided user IDs.
15. Do not claim all Indian banks are supported.
16. Do not claim email-derived transactions are bank-verified.
17. Add tests with every parser or business-rule change.
18. Add migrations for schema changes; do not rely on `EnsureCreated` in
    production.
19. Do not commit service-account JSON keys. On the VPS, keep any
    required Google credential files outside the repository with
    restricted permissions.
20. Keep secrets and environment-specific values out of source control.

### 20.1 Suggested implementation order

Ask Cursor to implement in this order: 1. Solution skeleton,
configuration, health endpoints, logging, CI. 2. Domain entities/enums
and EF Core schema/migrations. 3. Firebase token validation and user
provisioning. 4. OAuth state/connect-session/callback and envelope
encryption abstraction. 5. Gmail API client and watch renewal. 6. Pub/Sub
webhook and durable sync job. 7. History sync worker with
pagination/checkpoint/recovery. 8. Parser abstractions, fixture harness,
and one bank adapter at a time. 9. Transaction/event persistence and
deduplication. 10. Transaction read APIs. 11. FCM device registration
and notification outbox. 12. React Native screens and API integration.
13. Deletion/disconnect, observability, resilience, security hardening.

At the end of each step, build and test before moving on. If a
requirement is ambiguous, preserve the explicit assumptions in this spec
and ask before making a product-level change.

------------------------------------------------------------------------

## 21. Definition of done

A feature is done only when: - Acceptance criteria are met. - Automated
tests cover expected and failure behavior. - Authorization and tenant
isolation are verified. - Sensitive data handling is reviewed. -
Logs/metrics are sufficient to operate it. - Migrations and deployment
changes are included. - Failure modes and retry/idempotency behavior are
documented. - Mobile loading, empty, permission-denied, and error states
are implemented where relevant. - No unsupported product claims are
introduced.

**End of specification.**
