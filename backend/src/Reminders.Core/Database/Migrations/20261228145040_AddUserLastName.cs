using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reminders.Core.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddUserLastName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "last_name",
                table: "users",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "last_name",
                table: "users");
        }
    }
}
