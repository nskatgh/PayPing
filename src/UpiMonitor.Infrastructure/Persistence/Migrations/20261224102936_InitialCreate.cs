using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UpiMonitor.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "users",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                firebase_uid = table.Column<string>(type: "text", nullable: false),
                email = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                status = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_users", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "audit_events",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: true),
                action = table.Column<string>(type: "text", nullable: false),
                metadata_json = table.Column<string>(type: "jsonb", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_audit_events", x => x.id);
                table.ForeignKey(
                    name: "FK_audit_events_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "consent_records",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                purpose = table.Column<string>(type: "text", nullable: false),
                policy_version = table.Column<string>(type: "text", nullable: false),
                granted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_consent_records", x => x.id);
                table.ForeignKey(
                    name: "FK_consent_records_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "devices",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                platform = table.Column<string>(type: "text", nullable: false),
                fcm_token = table.Column<string>(type: "text", nullable: false),
                token_hash = table.Column<string>(type: "text", nullable: false),
                app_version = table.Column<string>(type: "text", nullable: true),
                last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                status = table.Column<string>(type: "text", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_devices", x => x.id);
                table.ForeignKey(
                    name: "FK_devices_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "gmail_accounts",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                google_subject = table.Column<string>(type: "text", nullable: false),
                gmail_address = table.Column<string>(type: "text", nullable: false),
                encrypted_refresh_token = table.Column<byte[]>(type: "bytea", nullable: true),
                token_key_version = table.Column<string>(type: "text", nullable: true),
                granted_scopes = table.Column<string[]>(type: "text[]", nullable: false),
                connection_status = table.Column<string>(type: "text", nullable: false),
                watch_expiration_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                last_history_id = table.Column<string>(type: "text", nullable: true),
                last_successful_sync_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                last_sync_status = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_gmail_accounts", x => x.id);
                table.ForeignKey(
                    name: "FK_gmail_accounts_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "oauth_states",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                state_hash = table.Column<string>(type: "text", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                consumed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_oauth_states", x => x.id);
                table.ForeignKey(
                    name: "FK_oauth_states_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "transactions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                direction = table.Column<string>(type: "text", nullable: false),
                amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                currency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false, defaultValue: "INR"),
                current_status = table.Column<string>(type: "text", nullable: false),
                counterparty_name = table.Column<string>(type: "text", nullable: true),
                counterparty_upi_id_encrypted = table.Column<byte[]>(type: "bytea", nullable: true),
                masked_account_identifier = table.Column<string>(type: "text", nullable: true),
                bank_name = table.Column<string>(type: "text", nullable: true),
                utr_reference = table.Column<string>(type: "text", nullable: true),
                transaction_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                first_detected_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                last_updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                confidence = table.Column<decimal>(type: "numeric(4,3)", precision: 4, scale: 3, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_transactions", x => x.id);
                table.ForeignKey(
                    name: "FK_transactions_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ingested_messages",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                gmail_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                gmail_message_id = table.Column<string>(type: "text", nullable: false),
                gmail_thread_id = table.Column<string>(type: "text", nullable: true),
                internal_date = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                sender_domain = table.Column<string>(type: "text", nullable: true),
                subject_fingerprint = table.Column<string>(type: "text", nullable: true),
                classification = table.Column<string>(type: "text", nullable: false),
                parser_name = table.Column<string>(type: "text", nullable: true),
                parser_version = table.Column<string>(type: "text", nullable: true),
                processing_status = table.Column<string>(type: "text", nullable: false),
                failure_code = table.Column<string>(type: "text", nullable: true),
                processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ingested_messages", x => x.id);
                table.ForeignKey(
                    name: "FK_ingested_messages_gmail_accounts_gmail_account_id",
                    column: x => x.gmail_account_id,
                    principalTable: "gmail_accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "sync_jobs",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                gmail_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                status = table.Column<string>(type: "text", nullable: false),
                lease_owner = table.Column<string>(type: "text", nullable: true),
                lease_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_sync_jobs", x => x.id);
                table.ForeignKey(
                    name: "FK_sync_jobs_gmail_accounts_gmail_account_id",
                    column: x => x.gmail_account_id,
                    principalTable: "gmail_accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "transaction_events",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                transaction_id = table.Column<Guid>(type: "uuid", nullable: false),
                source_message_id = table.Column<Guid>(type: "uuid", nullable: false),
                event_type = table.Column<string>(type: "text", nullable: false),
                event_status = table.Column<string>(type: "text", nullable: false),
                amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                event_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                parser_name = table.Column<string>(type: "text", nullable: false),
                parser_version = table.Column<string>(type: "text", nullable: false),
                confidence = table.Column<decimal>(type: "numeric(4,3)", precision: 4, scale: 3, nullable: true),
                event_fingerprint = table.Column<string>(type: "text", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_transaction_events", x => x.id);
                table.ForeignKey(
                    name: "FK_transaction_events_ingested_messages_source_message_id",
                    column: x => x.source_message_id,
                    principalTable: "ingested_messages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_transaction_events_transactions_transaction_id",
                    column: x => x.transaction_id,
                    principalTable: "transactions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "notification_outbox",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                device_id = table.Column<Guid>(type: "uuid", nullable: true),
                transaction_id = table.Column<Guid>(type: "uuid", nullable: true),
                transaction_event_id = table.Column<Guid>(type: "uuid", nullable: true),
                notification_type = table.Column<string>(type: "text", nullable: false),
                dedupe_key = table.Column<string>(type: "text", nullable: false),
                payload_version = table.Column<string>(type: "text", nullable: false),
                status = table.Column<string>(type: "text", nullable: false),
                attempt_count = table.Column<int>(type: "integer", nullable: false),
                next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                last_error_code = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_notification_outbox", x => x.id);
                table.ForeignKey(
                    name: "FK_notification_outbox_devices_device_id",
                    column: x => x.device_id,
                    principalTable: "devices",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_notification_outbox_transaction_events_transaction_event_id",
                    column: x => x.transaction_event_id,
                    principalTable: "transaction_events",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_notification_outbox_transactions_transaction_id",
                    column: x => x.transaction_id,
                    principalTable: "transactions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_notification_outbox_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_audit_events_user_id_created_at",
            table: "audit_events",
            columns: new[] { "user_id", "created_at" });

        migrationBuilder.CreateIndex(
            name: "IX_consent_records_user_id_purpose_policy_version",
            table: "consent_records",
            columns: new[] { "user_id", "purpose", "policy_version" });

        migrationBuilder.CreateIndex(
            name: "IX_devices_token_hash",
            table: "devices",
            column: "token_hash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_devices_user_id",
            table: "devices",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "ix_gmail_accounts_user_id_connected",
            table: "gmail_accounts",
            column: "user_id",
            unique: true,
            filter: "connection_status = 'connected'");

        migrationBuilder.CreateIndex(
            name: "ix_gmail_accounts_user_id_connection_status",
            table: "gmail_accounts",
            columns: new[] { "user_id", "connection_status" });

        migrationBuilder.CreateIndex(
            name: "IX_ingested_messages_gmail_account_id_gmail_message_id",
            table: "ingested_messages",
            columns: new[] { "gmail_account_id", "gmail_message_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_notification_outbox_dedupe_key",
            table: "notification_outbox",
            column: "dedupe_key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_notification_outbox_device_id",
            table: "notification_outbox",
            column: "device_id");

        migrationBuilder.CreateIndex(
            name: "IX_notification_outbox_status_next_attempt_at",
            table: "notification_outbox",
            columns: new[] { "status", "next_attempt_at" });

        migrationBuilder.CreateIndex(
            name: "IX_notification_outbox_transaction_event_id",
            table: "notification_outbox",
            column: "transaction_event_id");

        migrationBuilder.CreateIndex(
            name: "IX_notification_outbox_transaction_id",
            table: "notification_outbox",
            column: "transaction_id");

        migrationBuilder.CreateIndex(
            name: "IX_notification_outbox_user_id",
            table: "notification_outbox",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "IX_oauth_states_expires_at",
            table: "oauth_states",
            column: "expires_at");

        migrationBuilder.CreateIndex(
            name: "IX_oauth_states_state_hash",
            table: "oauth_states",
            column: "state_hash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_oauth_states_user_id",
            table: "oauth_states",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "IX_sync_jobs_gmail_account_id",
            table: "sync_jobs",
            column: "gmail_account_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_transaction_events_source_message_id_event_fingerprint",
            table: "transaction_events",
            columns: new[] { "source_message_id", "event_fingerprint" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_transaction_events_transaction_id",
            table: "transaction_events",
            column: "transaction_id");

        migrationBuilder.CreateIndex(
            name: "IX_transactions_user_id_transaction_at",
            table: "transactions",
            columns: new[] { "user_id", "transaction_at" });

        migrationBuilder.CreateIndex(
            name: "IX_transactions_user_id_utr_reference",
            table: "transactions",
            columns: new[] { "user_id", "utr_reference" });

        migrationBuilder.CreateIndex(
            name: "IX_users_firebase_uid",
            table: "users",
            column: "firebase_uid",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "audit_events");

        migrationBuilder.DropTable(
            name: "consent_records");

        migrationBuilder.DropTable(
            name: "notification_outbox");

        migrationBuilder.DropTable(
            name: "oauth_states");

        migrationBuilder.DropTable(
            name: "sync_jobs");

        migrationBuilder.DropTable(
            name: "devices");

        migrationBuilder.DropTable(
            name: "transaction_events");

        migrationBuilder.DropTable(
            name: "ingested_messages");

        migrationBuilder.DropTable(
            name: "transactions");

        migrationBuilder.DropTable(
            name: "gmail_accounts");

        migrationBuilder.DropTable(
            name: "users");
    }
}
