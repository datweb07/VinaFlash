using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaFlash.Infrastructure.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SeparatePlacementSkips : Migration
    {
        private const string Fake = """
            a."IsPassed" AND a."XpAwarded" = 0 AND a."DurationSeconds" = 30 AND a."SpokenCount" = 0
            AND a."CompletedAt" = a."CreatedAt"
            AND NOT EXISTS (SELECT 1 FROM lesson_attempts r
                            WHERE r."UserId" = a."UserId" AND r."LessonId" = a."LessonId" AND r."XpAwarded" > 0
                              AND r."CompletedAt" BETWEEN a."CompletedAt" - interval '1 day' AND a."CompletedAt" + interval '1 day')
            """;

        /// <summary>
        /// Chuyển lượt học giả do kiểm tra đầu vào tạo ra sang bảng riêng. Lượt học thật chỉ có 0 XP khi trong ngày
        /// đã có lượt được XP ở đúng bài đó (trần XP), nên không bị chuyển nhầm. Phần thưởng đã nhận giữ nguyên.
        /// </summary>
        public const string MoveFakeAttemptsSql = $"""
            INSERT INTO placement_skips ("Id", "UserId", "LessonId", "CreatedAt", "UpdatedAt", "IsDeleted")
            SELECT DISTINCT ON (a."UserId", a."LessonId") a."Id", a."UserId", a."LessonId", a."CreatedAt", a."UpdatedAt", a."IsDeleted"
            FROM lesson_attempts a WHERE {Fake}
            ORDER BY a."UserId", a."LessonId", a."CreatedAt"
            ON CONFLICT ("UserId", "LessonId") DO NOTHING;
            DELETE FROM lesson_attempts a WHERE {Fake};
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "placement_skips",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    LessonId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_placement_skips", x => x.Id);
                    table.ForeignKey(
                        name: "FK_placement_skips_lessons_LessonId",
                        column: x => x.LessonId,
                        principalTable: "lessons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_placement_skips_LessonId",
                table: "placement_skips",
                column: "LessonId");

            migrationBuilder.CreateIndex(
                name: "IX_placement_skips_UserId_LessonId",
                table: "placement_skips",
                columns: new[] { "UserId", "LessonId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_placement_skips_UserId_UpdatedAt",
                table: "placement_skips",
                columns: new[] { "UserId", "UpdatedAt" });

            migrationBuilder.Sql(MoveFakeAttemptsSql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO lesson_attempts ("Id", "UserId", "LessonId", "TotalQuestions", "CorrectCount", "WrongCount", "DurationSeconds",
                                             "SpokenCount", "XpAwarded", "IsPassed", "CompletedAt", "CreatedAt", "UpdatedAt", "IsDeleted")
                SELECT "Id", "UserId", "LessonId", 1, 1, 0, 30, 0, 0, TRUE, "CreatedAt", "CreatedAt", "UpdatedAt", "IsDeleted" FROM placement_skips;
                """);

            migrationBuilder.DropTable(
                name: "placement_skips");
        }
    }
}
