using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Format.Print.Api.Migrations
{
    /// <inheritdoc />
    public partial class OrderItemPrintSize : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "print_format",
                table: "print_order_item",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "print_height_mm",
                table: "print_order_item",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "print_width_mm",
                table: "print_order_item",
                type: "double precision",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "print_format",
                table: "print_order_item");

            migrationBuilder.DropColumn(
                name: "print_height_mm",
                table: "print_order_item");

            migrationBuilder.DropColumn(
                name: "print_width_mm",
                table: "print_order_item");
        }
    }
}
