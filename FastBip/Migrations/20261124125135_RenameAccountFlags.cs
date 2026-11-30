using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FastBip.Migrations
{
    /// <inheritdoc />
    public partial class RenameAccountFlags : Migration
    {
        /// <inheritdoc />
        // A pure rename, not a drop/recreate: the misspelled `isDeacticated` and the
        // never-read `isActive` now follow C# conventions without losing data.
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "isActive",
                table: "AspNetUsers",
                newName: "IsActive");

            migrationBuilder.RenameColumn(
                name: "isDeacticated",
                table: "AspNetUsers",
                newName: "IsDeactivated");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "IsActive",
                table: "AspNetUsers",
                newName: "isActive");

            migrationBuilder.RenameColumn(
                name: "IsDeactivated",
                table: "AspNetUsers",
                newName: "isDeacticated");
        }
    }
}
