using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FastBip.Migrations
{
    /// <inheritdoc />
    public partial class TenantLogo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "Logo",
                table: "Tenants",
                type: "bytea",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LogoUpdatedAt",
                table: "Tenants",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Logo",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "LogoUpdatedAt",
                table: "Tenants");
        }
    }
}
