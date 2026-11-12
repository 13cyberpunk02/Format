using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Format.Print.Api.Migrations
{
    /// <inheritdoc />
    public partial class JobStateMessage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "state_message",
                table: "jobs",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "state_message",
                table: "jobs");
        }
    }
}
