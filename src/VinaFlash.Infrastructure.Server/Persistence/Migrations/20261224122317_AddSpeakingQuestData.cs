using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaFlash.Infrastructure.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSpeakingQuestData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "SpeakingDisabled",
                table: "user_profile_stats",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "SpokenCount",
                table: "lesson_attempts",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SpeakingDisabled",
                table: "user_profile_stats");

            migrationBuilder.DropColumn(
                name: "SpokenCount",
                table: "lesson_attempts");
        }
    }
}
