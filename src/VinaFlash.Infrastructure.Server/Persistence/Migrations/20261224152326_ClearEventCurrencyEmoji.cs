using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaFlash.Infrastructure.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ClearEventCurrencyEmoji : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // App vẽ biểu tượng sự kiện bằng SVG; xóa hình ký tự còn lại trong dữ liệu cũ
            migrationBuilder.Sql("""UPDATE seasonal_events SET "CurrencyEmoji" = '';""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
