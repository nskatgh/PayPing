using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UpiMonitor.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddOAuthStatePkceVerifier : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<byte[]>(
            name: "code_verifier_encrypted",
            table: "oauth_states",
            type: "bytea",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "code_verifier_key_version",
            table: "oauth_states",
            type: "text",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "code_verifier_encrypted",
            table: "oauth_states");

        migrationBuilder.DropColumn(
            name: "code_verifier_key_version",
            table: "oauth_states");
    }
}
