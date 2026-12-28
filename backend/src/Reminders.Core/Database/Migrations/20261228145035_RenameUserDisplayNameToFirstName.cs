using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reminders.Core.Database.Migrations
{
    /// <inheritdoc />
    public partial class RenameUserDisplayNameToFirstName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "display_name",
                table: "users",
                newName: "first_name");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "first_name",
                table: "users",
                newName: "display_name");
        }
    }
}
