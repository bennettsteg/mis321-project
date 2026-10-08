using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace CraftStore.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveDevStaffSeed : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "Staff",
                keyColumn: "Id",
                keyValue: 1);

            migrationBuilder.DeleteData(
                table: "Staff",
                keyColumn: "Id",
                keyValue: 2);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "Staff",
                columns: new[] { "Id", "Email", "PasswordHash", "Role" },
                values: new object[,]
                {
                    { 1, "manager@craftstore.test", "$2a$11$oyhC50Ge5x8J1IcB9gbIKeBxSVP/my/8rr1.EDASPoacpBEY0DK8y", 1 },
                    { 2, "cashier@craftstore.test", "$2a$11$5dioioBf8yupp6Z0tuWhW.GBIF3NgCQFpqOpPGxjrIODiqXMKHifi", 0 }
                });
        }
    }
}
