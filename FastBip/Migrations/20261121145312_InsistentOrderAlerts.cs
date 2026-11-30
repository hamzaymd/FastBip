using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FastBip.Migrations
{
    /// <inheritdoc />
    public partial class InsistentOrderAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AcknowledgedAt",
                table: "PushOutbox",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RemainingAlerts",
                table: "PushOutbox",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AcknowledgedAt",
                table: "PushOutbox");

            migrationBuilder.DropColumn(
                name: "RemainingAlerts",
                table: "PushOutbox");
        }
    }
}
