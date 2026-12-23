using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaFlash.Infrastructure.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAchievements2QuestsAndActivityEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AchievedTier",
                table: "user_achievements",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "ClaimedAtUtc",
                table: "user_achievements",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ClaimedTier",
                table: "user_achievements",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsRewardClaimed",
                table: "user_achievements",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "BronzeThreshold",
                table: "achievements",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DiamondThreshold",
                table: "achievements",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GoldThreshold",
                table: "achievements",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "achievements",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Rarity",
                table: "achievements",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "RewardCoins",
                table: "achievements",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "RewardGems",
                table: "achievements",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "RewardItemCode",
                table: "achievements",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SilverThreshold",
                table: "achievements",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "activity_events",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventType = table.Column<int>(type: "integer", nullable: false),
                    PayloadJson = table.Column<string>(type: "jsonb", nullable: false),
                    Visibility = table.Column<int>(type: "integer", nullable: false),
                    DedupeKey = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_activity_events", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "quest_definitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    Period = table.Column<int>(type: "integer", nullable: false),
                    RuleType = table.Column<int>(type: "integer", nullable: false),
                    TargetValue = table.Column<int>(type: "integer", nullable: false),
                    RewardCoins = table.Column<int>(type: "integer", nullable: false),
                    RewardGems = table.Column<int>(type: "integer", nullable: false),
                    RewardItemCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_quest_definitions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "user_quest_progresses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    QuestDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    PeriodKey = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CurrentValue = table.Column<int>(type: "integer", nullable: false),
                    IsCompleted = table.Column<bool>(type: "boolean", nullable: false),
                    IsClaimed = table.Column<bool>(type: "boolean", nullable: false),
                    ClaimedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_quest_progresses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_user_quest_progresses_quest_definitions_QuestDefinitionId",
                        column: x => x.QuestDefinitionId,
                        principalTable: "quest_definitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_activity_events_DedupeKey",
                table: "activity_events",
                column: "DedupeKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_activity_events_UserId_CreatedAt",
                table: "activity_events",
                columns: new[] { "UserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_quest_definitions_Code",
                table: "quest_definitions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_quest_definitions_Period_SortOrder",
                table: "quest_definitions",
                columns: new[] { "Period", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_user_quest_progresses_QuestDefinitionId",
                table: "user_quest_progresses",
                column: "QuestDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_user_quest_progresses_UserId_QuestDefinitionId_PeriodKey",
                table: "user_quest_progresses",
                columns: new[] { "UserId", "QuestDefinitionId", "PeriodKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "activity_events");

            migrationBuilder.DropTable(
                name: "user_quest_progresses");

            migrationBuilder.DropTable(
                name: "quest_definitions");

            migrationBuilder.DropColumn(
                name: "AchievedTier",
                table: "user_achievements");

            migrationBuilder.DropColumn(
                name: "ClaimedAtUtc",
                table: "user_achievements");

            migrationBuilder.DropColumn(
                name: "ClaimedTier",
                table: "user_achievements");

            migrationBuilder.DropColumn(
                name: "IsRewardClaimed",
                table: "user_achievements");

            migrationBuilder.DropColumn(
                name: "BronzeThreshold",
                table: "achievements");

            migrationBuilder.DropColumn(
                name: "DiamondThreshold",
                table: "achievements");

            migrationBuilder.DropColumn(
                name: "GoldThreshold",
                table: "achievements");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "achievements");

            migrationBuilder.DropColumn(
                name: "Rarity",
                table: "achievements");

            migrationBuilder.DropColumn(
                name: "RewardCoins",
                table: "achievements");

            migrationBuilder.DropColumn(
                name: "RewardGems",
                table: "achievements");

            migrationBuilder.DropColumn(
                name: "RewardItemCode",
                table: "achievements");

            migrationBuilder.DropColumn(
                name: "SilverThreshold",
                table: "achievements");
        }
    }
}
