using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Format.Print.Api.Migrations
{
    /// <inheritdoc />
    public partial class PlotterAgentJobs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "agent_taken_at",
                table: "jobs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "sheet_file",
                table: "jobs",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "agent_taken_at",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "sheet_file",
                table: "jobs");
        }
    }
}
