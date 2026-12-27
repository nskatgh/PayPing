using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UpiMonitor.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddNotificationPreferences : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "notification_preferences",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                notify_credits = table.Column<bool>(type: "boolean", nullable: false),
                notify_debits = table.Column<bool>(type: "boolean", nullable: false),
                notify_status_updates = table.Column<bool>(type: "boolean", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_notification_preferences", x => x.user_id);
                table.ForeignKey(
                    name: "FK_notification_preferences_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "notification_preferences");
    }
}
