using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Format.Print.Api.Migrations
{
    /// <inheritdoc />
    public partial class OrderMonochrome : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "monochrome",
                table: "orders",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "monochrome",
                table: "orders");
        }
    }
}
