using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FastBip.Migrations
{
    /// <inheritdoc />
    public partial class EmployeeOrderRanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RestaurantEmployees_RestaurantId",
                table: "RestaurantEmployees");

            migrationBuilder.AddColumn<int>(
                name: "OrderRangeStart",
                table: "RestaurantEmployees",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Existing staff get their own 30-number block per store, in a stable
            // order: first employee 21–50, second 51–80, and so on.
            migrationBuilder.Sql("""
                UPDATE "RestaurantEmployees" AS re
                SET "OrderRangeStart" = 21 + ((ranked.rn - 1) * 30)
                FROM (
                    SELECT employee."UserId", employee."RestaurantId",
                           ROW_NUMBER() OVER (
                               PARTITION BY employee."RestaurantId"
                               ORDER BY account."FirstName", account."LastName", employee."UserId"
                           ) AS rn
                    FROM "RestaurantEmployees" AS employee
                    JOIN "AspNetUsers" AS account ON account."Id" = employee."UserId"
                ) AS ranked
                WHERE re."UserId" = ranked."UserId"
                  AND re."RestaurantId" = ranked."RestaurantId";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantEmployees_RestaurantId_OrderRangeStart",
                table: "RestaurantEmployees",
                columns: new[] { "RestaurantId", "OrderRangeStart" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RestaurantEmployees_RestaurantId_OrderRangeStart",
                table: "RestaurantEmployees");

            migrationBuilder.DropColumn(
                name: "OrderRangeStart",
                table: "RestaurantEmployees");

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantEmployees_RestaurantId",
                table: "RestaurantEmployees",
                column: "RestaurantId");
        }
    }
}
