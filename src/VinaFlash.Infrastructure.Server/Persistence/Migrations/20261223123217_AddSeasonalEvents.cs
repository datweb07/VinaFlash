using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaFlash.Infrastructure.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSeasonalEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "seasonal_events",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: false),
                    StartsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    TimeZoneId = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Priority = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    IsEmergencyDisabled = table.Column<bool>(type: "boolean", nullable: false),
                    CurrencyCode = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    CurrencyName = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    CurrencyEmoji = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    BannerTitle = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    BannerSubtitle = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    AccentHexLight = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    AccentHexDark = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    SurfaceTintHexLight = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    SurfaceTintHexDark = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    MascotHatKey = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    SoundThemeKey = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_seasonal_events", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "event_reward_tiers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SeasonalEventId = table.Column<Guid>(type: "uuid", nullable: false),
                    TierOrder = table.Column<int>(type: "integer", nullable: false),
                    RequiredCurrency = table.Column<int>(type: "integer", nullable: false),
                    Title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    RewardKind = table.Column<int>(type: "integer", nullable: false),
                    RewardAmount = table.Column<int>(type: "integer", nullable: false),
                    RewardItemCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_event_reward_tiers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_event_reward_tiers_seasonal_events_SeasonalEventId",
                        column: x => x.SeasonalEventId,
                        principalTable: "seasonal_events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "event_shop_items",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SeasonalEventId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    CostEventCurrency = table.Column<int>(type: "integer", nullable: false),
                    MaxPurchasesPerUser = table.Column<int>(type: "integer", nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    RewardKind = table.Column<int>(type: "integer", nullable: false),
                    RewardAmount = table.Column<int>(type: "integer", nullable: false),
                    RewardItemCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_event_shop_items", x => x.Id);
                    table.ForeignKey(
                        name: "FK_event_shop_items_seasonal_events_SeasonalEventId",
                        column: x => x.SeasonalEventId,
                        principalTable: "seasonal_events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "event_tasks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SeasonalEventId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    RuleType = table.Column<int>(type: "integer", nullable: false),
                    TargetValue = table.Column<int>(type: "integer", nullable: false),
                    CurrencyReward = table.Column<int>(type: "integer", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_event_tasks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_event_tasks_seasonal_events_SeasonalEventId",
                        column: x => x.SeasonalEventId,
                        principalTable: "seasonal_events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_event_progresses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SeasonalEventId = table.Column<Guid>(type: "uuid", nullable: false),
                    EarnedCurrencyTotal = table.Column<int>(type: "integer", nullable: false),
                    CurrentCurrencyBalance = table.Column<int>(type: "integer", nullable: false),
                    LessonsCompletedInEvent = table.Column<int>(type: "integer", nullable: false),
                    XpEarnedInEvent = table.Column<int>(type: "integer", nullable: false),
                    PerfectLessonsInEvent = table.Column<int>(type: "integer", nullable: false),
                    SpeakingCompletedInEvent = table.Column<int>(type: "integer", nullable: false),
                    PracticeSessionsInEvent = table.Column<int>(type: "integer", nullable: false),
                    ClaimedTaskCodesJson = table.Column<string>(type: "jsonb", nullable: false),
                    ClaimedTierOrdersJson = table.Column<string>(type: "jsonb", nullable: false),
                    PurchasedShopCountsJson = table.Column<string>(type: "jsonb", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_event_progresses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_user_event_progresses_seasonal_events_SeasonalEventId",
                        column: x => x.SeasonalEventId,
                        principalTable: "seasonal_events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_event_reward_tiers_SeasonalEventId_TierOrder",
                table: "event_reward_tiers",
                columns: new[] { "SeasonalEventId", "TierOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_event_shop_items_SeasonalEventId_Code",
                table: "event_shop_items",
                columns: new[] { "SeasonalEventId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_event_tasks_SeasonalEventId_Code",
                table: "event_tasks",
                columns: new[] { "SeasonalEventId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_seasonal_events_Code",
                table: "seasonal_events",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_seasonal_events_Status_StartsAtUtc_EndsAtUtc",
                table: "seasonal_events",
                columns: new[] { "Status", "StartsAtUtc", "EndsAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_user_event_progresses_SeasonalEventId",
                table: "user_event_progresses",
                column: "SeasonalEventId");

            migrationBuilder.CreateIndex(
                name: "IX_user_event_progresses_UserId_SeasonalEventId",
                table: "user_event_progresses",
                columns: new[] { "UserId", "SeasonalEventId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "event_reward_tiers");

            migrationBuilder.DropTable(
                name: "event_shop_items");

            migrationBuilder.DropTable(
                name: "event_tasks");

            migrationBuilder.DropTable(
                name: "user_event_progresses");

            migrationBuilder.DropTable(
                name: "seasonal_events");
        }
    }
}
