using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FastBip.Migrations
{
    /// <inheritdoc />
    public partial class PushNotificationLanguages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Language",
                table: "PushSubscriptions",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "en");

            migrationBuilder.AddColumn<string>(
                name: "Translations",
                table: "PushOutbox",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Language",
                table: "PushSubscriptions");

            migrationBuilder.DropColumn(
                name: "Translations",
                table: "PushOutbox");
        }
    }
}
