using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace CraftStore.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Categories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Name = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categories", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Products",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Name = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Price = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    CategoryId = table.Column<int>(type: "int", nullable: false),
                    Aisle = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    StockQuantity = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Products", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Products_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.InsertData(
                table: "Categories",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 1, "Paint" },
                    { 2, "Yarn" },
                    { 3, "Fabric" },
                    { 4, "Beads & Jewelry" }
                });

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

            migrationBuilder.CreateIndex(
                name: "IX_Products_CategoryId",
                table: "Products",
                column: "CategoryId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Products");

            migrationBuilder.DropTable(
                name: "Categories");
        }
    }
}
