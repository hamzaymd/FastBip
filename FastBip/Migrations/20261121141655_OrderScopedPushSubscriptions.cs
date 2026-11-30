using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FastBip.Migrations
{
    /// <inheritdoc />
    public partial class OrderScopedPushSubscriptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                table: "PushSubscriptions",
                type: "nvarchar(450)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AddColumn<Guid>(
                name: "OrderId",
                table: "PushSubscriptions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "StoreId",
                table: "PushOutbox",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AddColumn<Guid>(
                name: "OrderId",
                table: "PushOutbox",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PushSubscriptions_OrderId",
                table: "PushSubscriptions",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_PushOutbox_OrderId",
                table: "PushOutbox",
                column: "OrderId");

            migrationBuilder.AddForeignKey(
                name: "FK_PushSubscriptions_Orders_OrderId",
                table: "PushSubscriptions",
                column: "OrderId",
                principalTable: "Orders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PushSubscriptions_Orders_OrderId",
                table: "PushSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_PushSubscriptions_OrderId",
                table: "PushSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_PushOutbox_OrderId",
                table: "PushOutbox");

            migrationBuilder.DropColumn(
                name: "OrderId",
                table: "PushSubscriptions");

            migrationBuilder.DropColumn(
                name: "OrderId",
                table: "PushOutbox");

            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                table: "PushSubscriptions",
                type: "nvarchar(450)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "StoreId",
                table: "PushOutbox",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);
        }
    }
}
