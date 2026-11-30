using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FastBip.Migrations
{
    /// <inheritdoc />
    public partial class Tenants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AspNetUsers_Tenant_TenantId",
                table: "AspNetUsers");

            migrationBuilder.DropForeignKey(
                name: "FK_RestaurantEmployee_AspNetUsers_UserId",
                table: "RestaurantEmployee");

            migrationBuilder.DropForeignKey(
                name: "FK_RestaurantEmployee_Store_RestaurantId",
                table: "RestaurantEmployee");

            migrationBuilder.DropForeignKey(
                name: "FK_Store_Tenant_TenantId",
                table: "Store");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Tenant",
                table: "Tenant");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Store",
                table: "Store");

            migrationBuilder.DropPrimaryKey(
                name: "PK_RestaurantEmployee",
                table: "RestaurantEmployee");

            migrationBuilder.RenameTable(
                name: "Tenant",
                newName: "Tenants");

            migrationBuilder.RenameTable(
                name: "Store",
                newName: "Stores");

            migrationBuilder.RenameTable(
                name: "RestaurantEmployee",
                newName: "RestaurantEmployees");

            migrationBuilder.RenameIndex(
                name: "IX_Store_TenantId",
                table: "Stores",
                newName: "IX_Stores_TenantId");

            migrationBuilder.RenameIndex(
                name: "IX_RestaurantEmployee_RestaurantId",
                table: "RestaurantEmployees",
                newName: "IX_RestaurantEmployees_RestaurantId");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Tenants",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Stores",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Tenants",
                table: "Tenants",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Stores",
                table: "Stores",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RestaurantEmployees",
                table: "RestaurantEmployees",
                columns: new[] { "UserId", "RestaurantId" });

            migrationBuilder.AddForeignKey(
                name: "FK_AspNetUsers_Tenants_TenantId",
                table: "AspNetUsers",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RestaurantEmployees_AspNetUsers_UserId",
                table: "RestaurantEmployees",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_RestaurantEmployees_Stores_RestaurantId",
                table: "RestaurantEmployees",
                column: "RestaurantId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Stores_Tenants_TenantId",
                table: "Stores",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AspNetUsers_Tenants_TenantId",
                table: "AspNetUsers");

            migrationBuilder.DropForeignKey(
                name: "FK_RestaurantEmployees_AspNetUsers_UserId",
                table: "RestaurantEmployees");

            migrationBuilder.DropForeignKey(
                name: "FK_RestaurantEmployees_Stores_RestaurantId",
                table: "RestaurantEmployees");

            migrationBuilder.DropForeignKey(
                name: "FK_Stores_Tenants_TenantId",
                table: "Stores");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Tenants",
                table: "Tenants");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Stores",
                table: "Stores");

            migrationBuilder.DropPrimaryKey(
                name: "PK_RestaurantEmployees",
                table: "RestaurantEmployees");

            migrationBuilder.RenameTable(
                name: "Tenants",
                newName: "Tenant");

            migrationBuilder.RenameTable(
                name: "Stores",
                newName: "Store");

            migrationBuilder.RenameTable(
                name: "RestaurantEmployees",
                newName: "RestaurantEmployee");

            migrationBuilder.RenameIndex(
                name: "IX_Stores_TenantId",
                table: "Store",
                newName: "IX_Store_TenantId");

            migrationBuilder.RenameIndex(
                name: "IX_RestaurantEmployees_RestaurantId",
                table: "RestaurantEmployee",
                newName: "IX_RestaurantEmployee_RestaurantId");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Tenant",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Store",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.AddPrimaryKey(
                name: "PK_Tenant",
                table: "Tenant",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Store",
                table: "Store",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RestaurantEmployee",
                table: "RestaurantEmployee",
                columns: new[] { "UserId", "RestaurantId" });

            migrationBuilder.AddForeignKey(
                name: "FK_AspNetUsers_Tenant_TenantId",
                table: "AspNetUsers",
                column: "TenantId",
                principalTable: "Tenant",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_RestaurantEmployee_AspNetUsers_UserId",
                table: "RestaurantEmployee",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_RestaurantEmployee_Store_RestaurantId",
                table: "RestaurantEmployee",
                column: "RestaurantId",
                principalTable: "Store",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Store_Tenant_TenantId",
                table: "Store",
                column: "TenantId",
                principalTable: "Tenant",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
