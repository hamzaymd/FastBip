using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FastBip.Migrations
{
    /// <inheritdoc />
    public partial class PushReminderInterval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RepeatIntervalSeconds",
                table: "PushOutbox",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RepeatIntervalSeconds",
                table: "PushOutbox");
        }
    }
}
