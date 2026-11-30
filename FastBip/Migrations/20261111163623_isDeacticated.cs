using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FastBip.Migrations
{
    /// <inheritdoc />
    public partial class isDeacticated : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "isDeacticated",
                table: "AspNetUsers",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "isDeacticated",
                table: "AspNetUsers");
        }
    }
}
