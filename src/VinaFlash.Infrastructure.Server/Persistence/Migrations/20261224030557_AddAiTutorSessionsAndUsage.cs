using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaFlash.Infrastructure.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAiTutorSessionsAndUsage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ai_tutor_sessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ScenarioCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    ScenarioTitle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PersonaName = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    CefrLevel = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    TurnCount = table.Column<int>(type: "integer", nullable: false),
                    EstimatedCostUsd = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_tutor_sessions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ai_tutor_usage_logs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    UsageDateUtc = table.Column<DateOnly>(type: "date", nullable: false),
                    TurnsUsed = table.Column<int>(type: "integer", nullable: false),
                    TotalPromptTokens = table.Column<int>(type: "integer", nullable: false),
                    TotalCompletionTokens = table.Column<int>(type: "integer", nullable: false),
                    TotalEstimatedCostUsd = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_tutor_usage_logs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ai_tutor_messages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Role = table.Column<int>(type: "integer", nullable: false),
                    Content = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    GentleCorrectionJson = table.Column<string>(type: "jsonb", nullable: true),
                    PromptTokens = table.Column<int>(type: "integer", nullable: false),
                    CompletionTokens = table.Column<int>(type: "integer", nullable: false),
                    EstimatedCostUsd = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: false),
                    UsedVoiceInput = table.Column<bool>(type: "boolean", nullable: false),
                    ProviderName = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    ClientIdempotencyKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_tutor_messages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ai_tutor_messages_ai_tutor_sessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "ai_tutor_sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ai_tutor_messages_SessionId_ClientIdempotencyKey",
                table: "ai_tutor_messages",
                columns: new[] { "SessionId", "ClientIdempotencyKey" });

            migrationBuilder.CreateIndex(
                name: "IX_ai_tutor_messages_SessionId_CreatedAt",
                table: "ai_tutor_messages",
                columns: new[] { "SessionId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ai_tutor_sessions_UserId_CreatedAt",
                table: "ai_tutor_sessions",
                columns: new[] { "UserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ai_tutor_usage_logs_UsageDateUtc",
                table: "ai_tutor_usage_logs",
                column: "UsageDateUtc");

            migrationBuilder.CreateIndex(
                name: "IX_ai_tutor_usage_logs_UserId_UsageDateUtc",
                table: "ai_tutor_usage_logs",
                columns: new[] { "UserId", "UsageDateUtc" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ai_tutor_messages");

            migrationBuilder.DropTable(
                name: "ai_tutor_usage_logs");

            migrationBuilder.DropTable(
                name: "ai_tutor_sessions");
        }
    }
}
