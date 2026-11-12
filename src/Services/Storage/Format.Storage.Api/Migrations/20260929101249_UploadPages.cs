using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Format.Storage.Api.Migrations
{
    /// <inheritdoc />
    public partial class UploadPages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "page_count",
                table: "drawings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "page_number",
                table: "drawings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "upload_id",
                table: "drawings",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "ix_drawings_upload_id",
                table: "drawings",
                column: "upload_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_drawings_upload_id",
                table: "drawings");

            migrationBuilder.DropColumn(
                name: "page_count",
                table: "drawings");

            migrationBuilder.DropColumn(
                name: "page_number",
                table: "drawings");

            migrationBuilder.DropColumn(
                name: "upload_id",
                table: "drawings");
        }
    }
}
