using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Format.Storage.Api.Migrations
{
    /// <inheritdoc />
    public partial class UploadedByUser : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "uploaded_by",
                table: "drawings");

            migrationBuilder.AddColumn<Guid>(
                name: "uploaded_by_id",
                table: "drawings",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "uploaded_by_name",
                table: "drawings",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "ix_drawings_uploaded_by_id",
                table: "drawings",
                column: "uploaded_by_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_drawings_uploaded_by_id",
                table: "drawings");

            migrationBuilder.DropColumn(
                name: "uploaded_by_id",
                table: "drawings");

            migrationBuilder.DropColumn(
                name: "uploaded_by_name",
                table: "drawings");

            migrationBuilder.AddColumn<string>(
                name: "uploaded_by",
                table: "drawings",
                type: "character varying(128)",
                maxLength: 128,
                nullable: false,
                defaultValue: "");
        }
    }
}
