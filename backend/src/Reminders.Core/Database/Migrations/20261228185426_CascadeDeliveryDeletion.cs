using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reminders.Core.Database.Migrations
{
    /// <inheritdoc />
    public partial class CascadeDeliveryDeletion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_deliveries_channel_targets_team_id_target_id",
                table: "deliveries");

            migrationBuilder.AddForeignKey(
                name: "fk_deliveries_channel_targets_team_id_target_id",
                table: "deliveries",
                columns: new[] { "team_id", "target_id" },
                principalTable: "channel_targets",
                principalColumns: new[] { "team_id", "id" },
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_deliveries_channel_targets_team_id_target_id",
                table: "deliveries");

            migrationBuilder.AddForeignKey(
                name: "fk_deliveries_channel_targets_team_id_target_id",
                table: "deliveries",
                columns: new[] { "team_id", "target_id" },
                principalTable: "channel_targets",
                principalColumns: new[] { "team_id", "id" },
                onDelete: ReferentialAction.Restrict);
        }
    }
}
