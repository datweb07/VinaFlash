using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaFlash.Infrastructure.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLeague2AndAnomalyFlags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "league_seasons",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WeekKey = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    StartsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsFinalized = table.Column<bool>(type: "boolean", nullable: false),
                    FinalizedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_league_seasons", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "xp_anomaly_flags",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    WeekKey = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    XpInWindow = table.Column<int>(type: "integer", nullable: false),
                    ThresholdXpPerHour = table.Column<int>(type: "integer", nullable: false),
                    Reason = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    ReviewedByAdminId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_xp_anomaly_flags", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "league_groups",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LeagueSeasonId = table.Column<Guid>(type: "uuid", nullable: false),
                    Tier = table.Column<int>(type: "integer", nullable: false),
                    GroupNumber = table.Column<int>(type: "integer", nullable: false),
                    MemberCount = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_league_groups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_league_groups_league_seasons_LeagueSeasonId",
                        column: x => x.LeagueSeasonId,
                        principalTable: "league_seasons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "league_members",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LeagueSeasonId = table.Column<Guid>(type: "uuid", nullable: false),
                    LeagueGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Tier = table.Column<int>(type: "integer", nullable: false),
                    WeeklyXp = table.Column<int>(type: "integer", nullable: false),
                    LastXpEarnedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDisqualified = table.Column<bool>(type: "boolean", nullable: false),
                    FinalRank = table.Column<int>(type: "integer", nullable: true),
                    Outcome = table.Column<int>(type: "integer", nullable: false),
                    NextTier = table.Column<int>(type: "integer", nullable: true),
                    RewardCoins = table.Column<int>(type: "integer", nullable: false),
                    RewardGems = table.Column<int>(type: "integer", nullable: false),
                    RewardClaimed = table.Column<bool>(type: "boolean", nullable: false),
                    RewardClaimedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_league_members", x => x.Id);
                    table.ForeignKey(
                        name: "FK_league_members_league_groups_LeagueGroupId",
                        column: x => x.LeagueGroupId,
                        principalTable: "league_groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_league_groups_LeagueSeasonId_Tier_GroupNumber",
                table: "league_groups",
                columns: new[] { "LeagueSeasonId", "Tier", "GroupNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_league_members_LeagueGroupId_WeeklyXp",
                table: "league_members",
                columns: new[] { "LeagueGroupId", "WeeklyXp" });

            migrationBuilder.CreateIndex(
                name: "IX_league_members_LeagueSeasonId_UserId",
                table: "league_members",
                columns: new[] { "LeagueSeasonId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_league_seasons_IsFinalized_EndsAtUtc",
                table: "league_seasons",
                columns: new[] { "IsFinalized", "EndsAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_league_seasons_WeekKey",
                table: "league_seasons",
                column: "WeekKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_xp_anomaly_flags_Status_CreatedAt",
                table: "xp_anomaly_flags",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_xp_anomaly_flags_UserId_WeekKey",
                table: "xp_anomaly_flags",
                columns: new[] { "UserId", "WeekKey" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "league_members");

            migrationBuilder.DropTable(
                name: "xp_anomaly_flags");

            migrationBuilder.DropTable(
                name: "league_groups");

            migrationBuilder.DropTable(
                name: "league_seasons");
        }
    }
}
