using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Format.Print.Api.Migrations
{
    /// <inheritdoc />
    public partial class JobKeyColumn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_jobs_order_id",
                table: "jobs");

            migrationBuilder.AddColumn<string>(
                name: "key",
                table: "jobs",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "ix_jobs_order_id_key",
                table: "jobs",
                columns: new[] { "order_id", "key" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_jobs_order_id_key",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "key",
                table: "jobs");

            migrationBuilder.CreateIndex(
                name: "ix_jobs_order_id",
                table: "jobs",
                column: "order_id");
        }
    }
}
