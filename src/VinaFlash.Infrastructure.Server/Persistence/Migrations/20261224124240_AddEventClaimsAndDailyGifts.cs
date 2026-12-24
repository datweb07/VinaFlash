using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaFlash.Infrastructure.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEventClaimsAndDailyGifts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "user_event_progresses",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "event_claims",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SeasonalEventId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    RefKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    ResponseJson = table.Column<string>(type: "jsonb", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_event_claims", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "event_daily_gifts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SeasonalEventId = table.Column<Guid>(type: "uuid", nullable: false),
                    Step = table.Column<int>(type: "integer", nullable: false),
                    RequiredLessons = table.Column<int>(type: "integer", nullable: false),
                    CurrencyReward = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_event_daily_gifts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_event_daily_gifts_seasonal_events_SeasonalEventId",
                        column: x => x.SeasonalEventId,
                        principalTable: "seasonal_events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_event_claims_UserId_SeasonalEventId_Kind_RefKey",
                table: "event_claims",
                columns: new[] { "UserId", "SeasonalEventId", "Kind", "RefKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_event_daily_gifts_SeasonalEventId_Step",
                table: "event_daily_gifts",
                columns: new[] { "SeasonalEventId", "Step" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "event_claims");

            migrationBuilder.DropTable(
                name: "event_daily_gifts");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "user_event_progresses");
        }
    }
}
