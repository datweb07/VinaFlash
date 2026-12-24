using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaFlash.Infrastructure.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUserPrivacyCompliance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "user_privacy_compliances",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    BirthYear = table.Column<int>(type: "integer", nullable: true),
                    IsUnder16 = table.Column<bool>(type: "boolean", nullable: false),
                    PolicyVersionAccepted = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    PolicyAcceptedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    MicrophoneConsentGranted = table.Column<bool>(type: "boolean", nullable: false),
                    AiTutorConsentGranted = table.Column<bool>(type: "boolean", nullable: false),
                    AnalyticsConsentGranted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletionRequestedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ScheduledAnonymizationAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AnonymizedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletionReason = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_privacy_compliances", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_user_privacy_compliances_ScheduledAnonymizationAtUtc",
                table: "user_privacy_compliances",
                column: "ScheduledAnonymizationAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_user_privacy_compliances_UserId",
                table: "user_privacy_compliances",
                column: "UserId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "user_privacy_compliances");
        }
    }
}
