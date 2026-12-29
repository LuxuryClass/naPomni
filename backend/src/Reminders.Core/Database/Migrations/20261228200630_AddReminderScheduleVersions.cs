using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reminders.Core.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddReminderScheduleVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "reminder_schedule_versions",
                columns: table => new
                {
                    reminder_id = table.Column<Guid>(type: "uuid", nullable: false),
                    valid_until_exclusive = table.Column<DateOnly>(type: "date", nullable: false),
                    start_local = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    time_zone_id = table.Column<string>(type: "text", nullable: false),
                    repeat_unit = table.Column<int>(type: "integer", nullable: true),
                    repeat_every = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reminder_schedule_versions", x => new { x.reminder_id, x.valid_until_exclusive });
                    table.CheckConstraint("ck_reminder_schedule_versions_repeat_settings", "(repeat_unit IS NULL AND repeat_every IS NULL)\nOR\n(repeat_unit IS NOT NULL AND repeat_every IS NOT NULL AND repeat_every > 0)");
                    table.ForeignKey(
                        name: "fk_reminder_schedule_versions_reminders_reminder_id",
                        column: x => x.reminder_id,
                        principalTable: "reminders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "reminder_schedule_versions");
        }
    }
}
