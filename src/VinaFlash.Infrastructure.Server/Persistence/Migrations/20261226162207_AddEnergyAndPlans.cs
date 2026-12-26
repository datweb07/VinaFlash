using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaFlash.Infrastructure.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEnergyAndPlans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LostStreak",
                table: "user_profile_stats",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "LostStreakLastDay",
                table: "user_profile_stats",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "LostStreakOn",
                table: "user_profile_stats",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DurationDays",
                table: "top_up_packages",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "top_up_packages",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Tier",
                table: "top_up_packages",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "DurationDays",
                table: "payment_orders",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "payment_orders",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Tier",
                table: "payment_orders",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "ai_explanations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ExerciseId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContentKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    TextVi = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    ProviderName = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Uses = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_explanations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "energy_accounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Balance = table.Column<int>(type: "integer", nullable: false),
                    RefilledOn = table.Column<DateOnly>(type: "date", nullable: false),
                    WelcomeUntilUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RowVersion = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_energy_accounts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "energy_transactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<int>(type: "integer", nullable: false),
                    BalanceAfter = table.Column<int>(type: "integer", nullable: false),
                    Reason = table.Column<int>(type: "integer", nullable: false),
                    LessonId = table.Column<Guid>(type: "uuid", nullable: true),
                    DateLocal = table.Column<DateOnly>(type: "date", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_energy_transactions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "plan_periods",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Tier = table.Column<int>(type: "integer", nullable: false),
                    Source = table.Column<int>(type: "integer", nullable: false),
                    StartsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IdempotencyKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plan_periods", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "plan_usages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    UniqueKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Detail = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plan_usages", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ai_explanations_ExerciseId_ContentKey",
                table: "ai_explanations",
                columns: new[] { "ExerciseId", "ContentKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_energy_accounts_UserId",
                table: "energy_accounts",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_energy_transactions_IdempotencyKey",
                table: "energy_transactions",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_energy_transactions_Reason_CreatedAt",
                table: "energy_transactions",
                columns: new[] { "Reason", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_energy_transactions_UserId_LessonId",
                table: "energy_transactions",
                columns: new[] { "UserId", "LessonId" });

            migrationBuilder.CreateIndex(
                name: "IX_energy_transactions_UserId_Reason_DateLocal",
                table: "energy_transactions",
                columns: new[] { "UserId", "Reason", "DateLocal" });

            migrationBuilder.CreateIndex(
                name: "IX_plan_periods_EndsAtUtc",
                table: "plan_periods",
                column: "EndsAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_plan_periods_IdempotencyKey",
                table: "plan_periods",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_plan_periods_UserId_EndsAtUtc",
                table: "plan_periods",
                columns: new[] { "UserId", "EndsAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_plan_usages_UniqueKey",
                table: "plan_usages",
                column: "UniqueKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_plan_usages_UserId_Kind_CreatedAt",
                table: "plan_usages",
                columns: new[] { "UserId", "Kind", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ai_explanations");

            migrationBuilder.DropTable(
                name: "energy_accounts");

            migrationBuilder.DropTable(
                name: "energy_transactions");

            migrationBuilder.DropTable(
                name: "plan_periods");

            migrationBuilder.DropTable(
                name: "plan_usages");

            migrationBuilder.DropColumn(
                name: "LostStreak",
                table: "user_profile_stats");

            migrationBuilder.DropColumn(
                name: "LostStreakLastDay",
                table: "user_profile_stats");

            migrationBuilder.DropColumn(
                name: "LostStreakOn",
                table: "user_profile_stats");

            migrationBuilder.DropColumn(
                name: "DurationDays",
                table: "top_up_packages");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "top_up_packages");

            migrationBuilder.DropColumn(
                name: "Tier",
                table: "top_up_packages");

            migrationBuilder.DropColumn(
                name: "DurationDays",
                table: "payment_orders");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "payment_orders");

            migrationBuilder.DropColumn(
                name: "Tier",
                table: "payment_orders");
        }
    }
}
