using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EarlyAlert.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StudentListIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Students_IsActive_LastName_FirstName",
                table: "Students",
                columns: new[] { "IsActive", "LastName", "FirstName" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Students_IsActive_LastName_FirstName",
                table: "Students");
        }
    }
}
