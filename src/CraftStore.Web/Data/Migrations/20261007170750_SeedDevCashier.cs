using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CraftStore.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class SeedDevCashier : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "Staff",
                columns: new[] { "Id", "Email", "PasswordHash", "Role" },
                values: new object[] { 2, "cashier@craftstore.test", "$2a$11$5dioioBf8yupp6Z0tuWhW.GBIF3NgCQFpqOpPGxjrIODiqXMKHifi", 0 });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "Staff",
                keyColumn: "Id",
                keyValue: 2);
        }
    }
}
