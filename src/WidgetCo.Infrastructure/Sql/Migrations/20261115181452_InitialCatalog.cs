using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace WidgetCo.Infrastructure.Sql.Migrations
{
    /// <inheritdoc />
    public partial class InitialCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Categories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Products",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    Specifications = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Price = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Products", x => x.Id);
                    table.CheckConstraint("CK_Products_Price_Positive", "[Price] > 0");
                    table.CheckConstraint("CK_Products_Specifications_IsJson", "ISJSON([Specifications]) = 1");
                    table.ForeignKey(
                        name: "FK_Products_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProductImages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BlobName = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductImages", x => x.Id);
                    table.CheckConstraint("CK_ProductImages_Size", "[SizeBytes] > 0 AND [SizeBytes] <= 5242880");
                    table.ForeignKey(
                        name: "FK_ProductImages_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Categories",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 1, "Widgets" },
                    { 2, "Gadgets" },
                    { 3, "Accessories" }
                });

            migrationBuilder.InsertData(
                table: "Products",
                columns: new[] { "Id", "CategoryId", "Description", "IsActive", "Name", "Price", "Specifications" },
                values: new object[,]
                {
                    { new Guid("00882d8e-3c45-42bf-be1b-1ab1ee6702c0"), 2, "Gadget Home: part of the WidgetCo demo catalog.", true, "Gadget Home", 129.00m, "{\"Power\":\"230 V\"}" },
                    { new Guid("1432695a-98bb-4179-8138-ccddfdc1fbf9"), 3, "Spare Battery: part of the WidgetCo demo catalog.", true, "Spare Battery", 18.00m, "{\"Capacity\":\"2000 mAh\"}" },
                    { new Guid("31a6b8a4-0f91-4d0e-b51d-596f2ba1c9ac"), 1, "Widget Pro: part of the WidgetCo demo catalog.", true, "Widget Pro", 19.95m, "{\"Weight\":\"250 g\",\"Colour\":\"Graphite\"}" },
                    { new Guid("38e56cdc-ef6b-4b95-b288-4fbf53bd7b10"), 2, "Gadget Smart: part of the WidgetCo demo catalog.", true, "Gadget Smart", 99.95m, "{\"Connectivity\":\"Bluetooth 5.3\"}" },
                    { new Guid("52b90b75-5f84-4a14-a313-a9a3c2bbc474"), 2, "Gadget Travel: part of the WidgetCo demo catalog.", true, "Gadget Travel", 45.00m, "{\"Size\":\"10 x 6 cm\"}" },
                    { new Guid("74a1f5d5-1284-45df-9f35-c0f2ea04d923"), 1, "Widget Max: part of the WidgetCo demo catalog.", true, "Widget Max", 39.50m, "{\"Weight\":\"600 g\",\"Colour\":\"Black\"}" },
                    { new Guid("8796756f-abd3-4c91-bdb5-ab73f98f88b5"), 1, "Widget Kids: part of the WidgetCo demo catalog.", true, "Widget Kids", 7.49m, "{\"Age\":\"6\\u002B\"}" },
                    { new Guid("904b4979-eb20-4b0f-90f9-3440f9a949eb"), 3, "Cleaning Kit: part of the WidgetCo demo catalog.", true, "Cleaning Kit", 6.50m, "{}" },
                    { new Guid("981cf381-1abe-42a6-9feb-07e313069f09"), 3, "Widget Case: part of the WidgetCo demo catalog.", true, "Widget Case", 12.95m, "{\"Fits\":\"Widget Pro, Widget Max\"}" },
                    { new Guid("9dcb5e85-1a5d-499c-9f4f-7d398101d47d"), 1, "Widget Turbo: part of the WidgetCo demo catalog.", true, "Widget Turbo", 49.99m, "{\"Speed\":\"3000 rpm\"}" },
                    { new Guid("a5d148e2-8044-47f4-b75f-8c7ff119fae6"), 3, "Wall Mount: part of the WidgetCo demo catalog.", true, "Wall Mount", 15.00m, "{\"Screws\":\"Included\"}" },
                    { new Guid("b41c2a18-8812-4247-b040-55bab53e5553"), 1, "Widget Duo: part of the WidgetCo demo catalog.", true, "Widget Duo", 27.00m, "{\"Pieces\":\"2\"}" },
                    { new Guid("c4324d06-52a0-4ad6-b643-a006bab3efb4"), 2, "Gadget Air: part of the WidgetCo demo catalog.", true, "Gadget Air", 79.00m, "{\"Battery\":\"3000 mAh\",\"Weight\":\"120 g\"}" },
                    { new Guid("cb57b786-e7f3-40ef-b9b7-34476d96777d"), 3, "Charging Cable: part of the WidgetCo demo catalog.", true, "Charging Cable", 8.95m, "{\"Length\":\"1 m\",\"Connector\":\"USB-C\"}" },
                    { new Guid("d0d3442d-e560-42d6-b36c-fd706d1a2e57"), 1, "Widget Eco: part of the WidgetCo demo catalog.", true, "Widget Eco", 14.95m, "{\"Material\":\"Recycled plastic\"}" },
                    { new Guid("dac16e2a-3668-4ff3-a19a-22df211ba5d1"), 1, "Widget Classic (discontinued): part of the WidgetCo demo catalog.", false, "Widget Classic (discontinued)", 11.95m, "{}" },
                    { new Guid("f1a37d18-d5b0-4bdd-aaa1-af23cf962dbc"), 3, "Gift Wrap: part of the WidgetCo demo catalog.", true, "Gift Wrap", 2.95m, "{}" },
                    { new Guid("f42129e9-e423-472f-81fc-2eb3ecc86c6e"), 2, "Gadget Lite: part of the WidgetCo demo catalog.", true, "Gadget Lite", 24.95m, "{\"Battery\":\"800 mAh\"}" },
                    { new Guid("facfcf2e-00df-46a2-b950-c68b42af352d"), 2, "Gadget One: part of the WidgetCo demo catalog.", true, "Gadget One", 59.00m, "{\"Battery\":\"2000 mAh\"}" },
                    { new Guid("ffca1a31-1c2b-4c2b-ada4-a870c5fffa77"), 1, "Widget Mini: part of the WidgetCo demo catalog.", true, "Widget Mini", 9.95m, "{\"Weight\":\"90 g\",\"Colour\":\"White\"}" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Categories_Name",
                table: "Categories",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductImages_ProductId",
                table: "ProductImages",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_CategoryId_IsActive",
                table: "Products",
                columns: new[] { "CategoryId", "IsActive" })
                .Annotation("SqlServer:Include", new[] { "Name", "Price" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProductImages");

            migrationBuilder.DropTable(
                name: "Products");

            migrationBuilder.DropTable(
                name: "Categories");
        }
    }
}
