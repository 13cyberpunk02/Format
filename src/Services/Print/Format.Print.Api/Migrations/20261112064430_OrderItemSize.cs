using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Format.Print.Api.Migrations
{
    /// <inheritdoc />
    public partial class OrderItemSize : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "height_mm",
                table: "print_order_item",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "width_mm",
                table: "print_order_item",
                type: "double precision",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "height_mm",
                table: "print_order_item");

            migrationBuilder.DropColumn(
                name: "width_mm",
                table: "print_order_item");
        }
    }
}
