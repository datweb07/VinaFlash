using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaFlash.Infrastructure.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAvatarAndCharacterProfile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "avatar_parts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Layer = table.Column<int>(type: "integer", nullable: false),
                    AssetKey = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    PrimaryColorHex = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    SecondaryColorHex = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    UnlockSource = table.Column<int>(type: "integer", nullable: false),
                    ShopItemCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    RequiredAchievementCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    IsDefault = table.Column<bool>(type: "boolean", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_avatar_parts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "profile_titles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    UnlockSource = table.Column<int>(type: "integer", nullable: false),
                    ShopItemCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    IsDefault = table.Column<bool>(type: "boolean", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_profile_titles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "user_avatars",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    BackgroundCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    BodyCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    FaceCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    HairCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    HatCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    AccessoryCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    FrameCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_avatars", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "user_profile_customizations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Username = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    FriendCode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    SelectedTitleCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    ShowcasedAchievementIdsJson = table.Column<string>(type: "jsonb", nullable: false),
                    Visibility = table.Column<int>(type: "integer", nullable: false),
                    ShowStreakOnProfile = table.Column<bool>(type: "boolean", nullable: false),
                    ShowActivityOnFeed = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_profile_customizations", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_avatar_parts_Code",
                table: "avatar_parts",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_avatar_parts_Layer_SortOrder",
                table: "avatar_parts",
                columns: new[] { "Layer", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_profile_titles_Code",
                table: "profile_titles",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_user_avatars_UserId",
                table: "user_avatars",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_user_profile_customizations_FriendCode",
                table: "user_profile_customizations",
                column: "FriendCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_user_profile_customizations_UserId",
                table: "user_profile_customizations",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_user_profile_customizations_Username",
                table: "user_profile_customizations",
                column: "Username",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "avatar_parts");

            migrationBuilder.DropTable(
                name: "profile_titles");

            migrationBuilder.DropTable(
                name: "user_avatars");

            migrationBuilder.DropTable(
                name: "user_profile_customizations");
        }
    }
}
