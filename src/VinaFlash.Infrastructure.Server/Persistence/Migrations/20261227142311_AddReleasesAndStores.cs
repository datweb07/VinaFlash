using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaFlash.Infrastructure.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReleasesAndStores : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "app_platform_supports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Platform = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    MinOs = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    TestedOs = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    EndsOn = table.Column<DateOnly>(type: "date", nullable: true),
                    NoteVi = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    NoteEn = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    IsBeta = table.Column<bool>(type: "boolean", nullable: false),
                    MinimumVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    Nudge = table.Column<int>(type: "integer", nullable: false),
                    NudgeVi = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: true),
                    NudgeEn = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_app_platform_supports", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "app_releases",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Platform = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    State = table.Column<int>(type: "integer", nullable: false),
                    PublishedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AnnounceAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SourceNotes = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: true),
                    NotesVi = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    NotesEn = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    Reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    FilesJson = table.Column<string>(type: "jsonb", nullable: false),
                    PageUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_app_releases", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "store_listings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Platform = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    SubmittedOn = table.Column<DateOnly>(type: "date", nullable: true),
                    State = table.Column<int>(type: "integer", nullable: false),
                    Link = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_store_listings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_app_platform_supports_Platform",
                table: "app_platform_supports",
                column: "Platform",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_app_releases_Version_Platform",
                table: "app_releases",
                columns: new[] { "Version", "Platform" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "app_platform_supports");

            migrationBuilder.DropTable(
                name: "app_releases");

            migrationBuilder.DropTable(
                name: "store_listings");
        }
    }
}
