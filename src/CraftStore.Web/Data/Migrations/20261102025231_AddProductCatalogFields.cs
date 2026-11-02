using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace CraftStore.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProductCatalogFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "Products",
                keyColumn: "Id",
                keyValue: 1);

            migrationBuilder.DeleteData(
                table: "Products",
                keyColumn: "Id",
                keyValue: 2);

            migrationBuilder.DeleteData(
                table: "Products",
                keyColumn: "Id",
                keyValue: 3);

            migrationBuilder.DeleteData(
                table: "Products",
                keyColumn: "Id",
                keyValue: 4);

            migrationBuilder.DeleteData(
                table: "Products",
                keyColumn: "Id",
                keyValue: 5);

            migrationBuilder.DeleteData(
                table: "Products",
                keyColumn: "Id",
                keyValue: 6);

            migrationBuilder.DeleteData(
                table: "Products",
                keyColumn: "Id",
                keyValue: 7);

            migrationBuilder.DeleteData(
                table: "Products",
                keyColumn: "Id",
                keyValue: 8);

            migrationBuilder.DeleteData(
                table: "Products",
                keyColumn: "Id",
                keyValue: 9);

            migrationBuilder.DeleteData(
                table: "Products",
                keyColumn: "Id",
                keyValue: 10);

            migrationBuilder.AddColumn<string>(
                name: "Brand",
                table: "Products",
                type: "longtext",
                nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "Products",
                type: "longtext",
                nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<bool>(
                name: "Featured",
                table: "Products",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.InsertData(
                table: "Categories",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 5, "Drawing & Sketching" },
                    { 6, "Paper & Scrapbooking" },
                    { 7, "Sewing Notions" },
                    { 8, "Candle & Soap Making" },
                    { 9, "Woodcraft" },
                    { 10, "Floral & Garden" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "Categories",
                keyColumn: "Id",
                keyValue: 5);

            migrationBuilder.DeleteData(
                table: "Categories",
                keyColumn: "Id",
                keyValue: 6);

            migrationBuilder.DeleteData(
                table: "Categories",
                keyColumn: "Id",
                keyValue: 7);

            migrationBuilder.DeleteData(
                table: "Categories",
                keyColumn: "Id",
                keyValue: 8);

            migrationBuilder.DeleteData(
                table: "Categories",
                keyColumn: "Id",
                keyValue: 9);

            migrationBuilder.DeleteData(
                table: "Categories",
                keyColumn: "Id",
                keyValue: 10);

            migrationBuilder.DropColumn(
                name: "Brand",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "Featured",
                table: "Products");

            migrationBuilder.InsertData(
                table: "Products",
                columns: new[] { "Id", "Aisle", "CategoryId", "Name", "Price", "StockQuantity" },
                values: new object[,]
                {
                    { 1, "Aisle 5", 1, "Acrylic Paint Set (12 Colors)", 12.99m, 24 },
                    { 2, "Aisle 5", 1, "Watercolor Tube Set", 24.50m, 10 },
                    { 3, "Aisle 5", 1, "Paint Brush Variety Pack", 9.75m, 40 },
                    { 4, "Aisle 2", 2, "Wool Yarn Skein - Cream", 6.00m, 60 },
                    { 5, "Aisle 2", 2, "Cotton Yarn Skein - Blue", 8.25m, 0 },
                    { 6, "Aisle 2", 2, "Chunky Knit Yarn - Grey", 14.00m, 18 },
                    { 7, "Aisle 8", 3, "Cotton Fabric Bundle (5 yd)", 29.99m, 15 },
                    { 8, "Aisle 8", 3, "Felt Sheets (Assorted Colors)", 5.50m, 50 },
                    { 9, "Aisle 11", 4, "Glass Bead Assortment", 11.25m, 33 },
                    { 10, "Aisle 11", 4, "Jewelry Wire Spool", 7.00m, 0 }
                });
        }
    }
}
