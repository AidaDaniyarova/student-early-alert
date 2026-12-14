using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EarlyAlert.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StudentRetention : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AnonymisedAtUtc",
                table: "Students",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LeftAtUtc",
                table: "Students",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Students_IsActive_LeftAtUtc",
                table: "Students",
                columns: new[] { "IsActive", "LeftAtUtc" },
                filter: "[AnonymisedAtUtc] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Students_IsActive_LeftAtUtc",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "AnonymisedAtUtc",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "LeftAtUtc",
                table: "Students");
        }
    }
}
