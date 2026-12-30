using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaFlash.Infrastructure.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBong : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AiConsentVersion",
                table: "user_privacy_compliances",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AiMemoryOff",
                table: "user_privacy_compliances",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ai_memories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Text = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_memories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ai_model_calls",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Model = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    AtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Outcome = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    FirstTextMs = table.Column<int>(type: "integer", nullable: true),
                    TotalMs = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_model_calls", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ai_model_days",
                columns: table => new
                {
                    Model = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    Used = table.Column<int>(type: "integer", nullable: false),
                    MinuteUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    MinuteUsed = table.Column<int>(type: "integer", nullable: false),
                    RestUntilUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Fallbacks = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_model_days", x => new { x.Model, x.Day });
                });

            migrationBuilder.CreateIndex(
                name: "IX_ai_memories_UserId_CreatedAtUtc",
                table: "ai_memories",
                columns: new[] { "UserId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ai_model_calls_AtUtc",
                table: "ai_model_calls",
                column: "AtUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ai_memories");

            migrationBuilder.DropTable(
                name: "ai_model_calls");

            migrationBuilder.DropTable(
                name: "ai_model_days");

            migrationBuilder.DropColumn(
                name: "AiConsentVersion",
                table: "user_privacy_compliances");

            migrationBuilder.DropColumn(
                name: "AiMemoryOff",
                table: "user_privacy_compliances");
        }
    }
}
