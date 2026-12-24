using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaFlash.Infrastructure.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRichContentLibrary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "daily_word_idioms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FeatureDate = table.Column<DateOnly>(type: "date", nullable: false),
                    IsIdiom = table.Column<bool>(type: "boolean", nullable: false),
                    Expression = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Ipa = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    MeaningVi = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    ExampleEn = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    ExampleVi = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    UsageTipVi = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    CefrLevel = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_daily_word_idioms", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "dictionary_entries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Word = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Ipa = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    PartOfSpeech = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    MeaningVi = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    ExampleEn = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    ExampleVi = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    CefrLevel = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dictionary_entries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "story_readings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Slug = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Title = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    Subtitle = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    CefrLevel = table.Column<int>(type: "integer", nullable: false),
                    Topic = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    IsDialogue = table.Column<bool>(type: "boolean", nullable: false),
                    LinesJson = table.Column<string>(type: "jsonb", nullable: false),
                    QuestionsJson = table.Column<string>(type: "jsonb", nullable: false),
                    EstimatedMinutes = table.Column<int>(type: "integer", nullable: false),
                    EstimatedBytes = table.Column<long>(type: "bigint", nullable: false),
                    IsPublished = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_story_readings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_daily_word_idioms_FeatureDate_IsIdiom",
                table: "daily_word_idioms",
                columns: new[] { "FeatureDate", "IsIdiom" });

            migrationBuilder.CreateIndex(
                name: "IX_dictionary_entries_Word",
                table: "dictionary_entries",
                column: "Word",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_story_readings_IsPublished_CefrLevel",
                table: "story_readings",
                columns: new[] { "IsPublished", "CefrLevel" });

            migrationBuilder.CreateIndex(
                name: "IX_story_readings_Slug",
                table: "story_readings",
                column: "Slug",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "daily_word_idioms");

            migrationBuilder.DropTable(
                name: "dictionary_entries");

            migrationBuilder.DropTable(
                name: "story_readings");
        }
    }
}
