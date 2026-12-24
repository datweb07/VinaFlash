using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaFlash.Infrastructure.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPersonalizationAndProficiency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "proficiency_snapshots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecordedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Source = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    ListeningScore = table.Column<int>(type: "integer", nullable: false),
                    SpeakingScore = table.Column<int>(type: "integer", nullable: false),
                    ReadingScore = table.Column<int>(type: "integer", nullable: false),
                    WritingScore = table.Column<int>(type: "integer", nullable: false),
                    VocabularyScore = table.Column<int>(type: "integer", nullable: false),
                    OverallScore = table.Column<int>(type: "integer", nullable: false),
                    EstimatedCefr = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_proficiency_snapshots", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "user_learning_goals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    GoalType = table.Column<int>(type: "integer", nullable: false),
                    CurrentEstimatedCefr = table.Column<int>(type: "integer", nullable: false),
                    TargetCefr = table.Column<int>(type: "integer", nullable: false),
                    DailyMinutesTarget = table.Column<int>(type: "integer", nullable: false),
                    LastPlacementTestAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_learning_goals", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_proficiency_snapshots_UserId_RecordedAtUtc",
                table: "proficiency_snapshots",
                columns: new[] { "UserId", "RecordedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_user_learning_goals_UserId",
                table: "user_learning_goals",
                column: "UserId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "proficiency_snapshots");

            migrationBuilder.DropTable(
                name: "user_learning_goals");
        }
    }
}
