using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReadingTracker.Gateway.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWidgetTokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WidgetTokens",
                schema: "gateway",
                columns: table => new
                {
                    ReaderId = table.Column<string>(type: "text", nullable: false),
                    SecretHash = table.Column<string>(type: "text", nullable: false),
                    TimeZone = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WidgetTokens", x => x.ReaderId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WidgetTokens_SecretHash",
                schema: "gateway",
                table: "WidgetTokens",
                column: "SecretHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WidgetTokens",
                schema: "gateway");
        }
    }
}
