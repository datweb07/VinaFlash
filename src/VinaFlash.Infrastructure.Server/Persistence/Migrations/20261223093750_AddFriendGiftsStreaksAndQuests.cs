using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaFlash.Infrastructure.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFriendGiftsStreaksAndQuests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "friend_gifts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SenderUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReceiverUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    GiftCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    GiftName = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: false),
                    RewardKind = table.Column<int>(type: "integer", nullable: false),
                    RewardAmount = table.Column<int>(type: "integer", nullable: false),
                    PresetMessageCode = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    OpenedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_friend_gifts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "friend_streaks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserAId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserBId = table.Column<Guid>(type: "uuid", nullable: false),
                    CurrentStreak = table.Column<int>(type: "integer", nullable: false),
                    LongestStreak = table.Column<int>(type: "integer", nullable: false),
                    UserALastLocalDate = table.Column<DateOnly>(type: "date", nullable: true),
                    UserBLastLocalDate = table.Column<DateOnly>(type: "date", nullable: true),
                    LastCompletedSharedDate = table.Column<DateOnly>(type: "date", nullable: true),
                    LastNudgedByUserAAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastNudgedByUserBAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_friend_streaks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "friends_quests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserAId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserBId = table.Column<Guid>(type: "uuid", nullable: false),
                    WeekKey = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Title = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    TargetXp = table.Column<int>(type: "integer", nullable: false),
                    UserAXp = table.Column<int>(type: "integer", nullable: false),
                    UserBXp = table.Column<int>(type: "integer", nullable: false),
                    RewardCoins = table.Column<int>(type: "integer", nullable: false),
                    RewardGems = table.Column<int>(type: "integer", nullable: false),
                    UserAClaimed = table.Column<bool>(type: "boolean", nullable: false),
                    UserBClaimed = table.Column<bool>(type: "boolean", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_friends_quests", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_friend_gifts_IdempotencyKey",
                table: "friend_gifts",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_friend_gifts_ReceiverUserId_Status_CreatedAt",
                table: "friend_gifts",
                columns: new[] { "ReceiverUserId", "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_friend_gifts_SenderUserId_CreatedAt",
                table: "friend_gifts",
                columns: new[] { "SenderUserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_friend_streaks_UserAId_UserBId",
                table: "friend_streaks",
                columns: new[] { "UserAId", "UserBId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_friends_quests_UserAId_UserBId_WeekKey",
                table: "friends_quests",
                columns: new[] { "UserAId", "UserBId", "WeekKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_friends_quests_WeekKey",
                table: "friends_quests",
                column: "WeekKey");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "friend_gifts");

            migrationBuilder.DropTable(
                name: "friend_streaks");

            migrationBuilder.DropTable(
                name: "friends_quests");
        }
    }
}
