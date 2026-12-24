using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaFlash.Infrastructure.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNotificationsAndPasswordReset : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CountsTowardCap",
                table: "notification_logs",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "DedupeKey",
                table: "notification_logs",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BlockedCount",
                table: "notification_campaigns",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "FailedCount",
                table: "notification_campaigns",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PushedCount",
                table: "notification_campaigns",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "password_reset_codes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CodeHash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    UsedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_password_reset_codes", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_notification_logs_UserId_DedupeKey",
                table: "notification_logs",
                columns: new[] { "UserId", "DedupeKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_password_reset_codes_UserId_CreatedAt",
                table: "password_reset_codes",
                columns: new[] { "UserId", "CreatedAt" });

            // Công tắc đẩy thông báo, mặc định tắt, để trang quản trị hiện sẵn mà bật
            migrationBuilder.Sql("""
                INSERT INTO app_settings ("Id", "Key", "ValueJson", "Description", "CreatedAt", "UpdatedAt", "IsDeleted")
                SELECT gen_random_uuid(), 'notifications.fcm.enabled', 'false', 'Đẩy thông báo qua Firebase (FCM)', now(), now(), false
                WHERE NOT EXISTS (SELECT 1 FROM app_settings WHERE "Key" = 'notifications.fcm.enabled');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "password_reset_codes");

            migrationBuilder.DropIndex(
                name: "IX_notification_logs_UserId_DedupeKey",
                table: "notification_logs");

            migrationBuilder.DropColumn(
                name: "CountsTowardCap",
                table: "notification_logs");

            migrationBuilder.DropColumn(
                name: "DedupeKey",
                table: "notification_logs");

            migrationBuilder.DropColumn(
                name: "BlockedCount",
                table: "notification_campaigns");

            migrationBuilder.DropColumn(
                name: "FailedCount",
                table: "notification_campaigns");

            migrationBuilder.DropColumn(
                name: "PushedCount",
                table: "notification_campaigns");
        }
    }
}
