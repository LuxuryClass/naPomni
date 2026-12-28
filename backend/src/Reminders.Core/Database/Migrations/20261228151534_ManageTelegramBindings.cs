using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reminders.Core.Database.Migrations
{
    /// <inheritdoc />
    public partial class ManageTelegramBindings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_channel_targets_type_address",
                table: "channel_targets");

            migrationBuilder.DropIndex(
                name: "ix_channel_bindings_team_id",
                table: "channel_bindings");

            migrationBuilder.AddColumn<string>(
                name: "chat_link",
                table: "channel_targets",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "detached_at",
                table: "channel_targets",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "cancelled_at",
                table: "channel_bindings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "failure_reason",
                table: "channel_bindings",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "kind",
                table: "channel_bindings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "target_id",
                table: "channel_bindings",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_channel_targets_team_id_type",
                table: "channel_targets",
                columns: new[] { "team_id", "type" },
                unique: true,
                filter: "detached_at IS NULL AND type = 0");

            migrationBuilder.CreateIndex(
                name: "ix_channel_targets_type_address",
                table: "channel_targets",
                columns: new[] { "type", "address" },
                unique: true,
                filter: "detached_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_channel_bindings_team_id_target_id",
                table: "channel_bindings",
                columns: new[] { "team_id", "target_id" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_channel_bindings_kind",
                table: "channel_bindings",
                sql: "(kind = 0 AND target_id IS NULL)\r\nOR (kind IN (1, 2) AND target_id IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_channel_bindings_result",
                table: "channel_bindings",
                sql: "num_nonnulls(used_at, cancelled_at, failure_reason) <= 1");

            migrationBuilder.AddForeignKey(
                name: "fk_channel_bindings_channel_targets_team_id_target_id",
                table: "channel_bindings",
                columns: new[] { "team_id", "target_id" },
                principalTable: "channel_targets",
                principalColumns: new[] { "team_id", "id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_channel_bindings_channel_targets_team_id_target_id",
                table: "channel_bindings");

            migrationBuilder.DropIndex(
                name: "ix_channel_targets_team_id_type",
                table: "channel_targets");

            migrationBuilder.DropIndex(
                name: "ix_channel_targets_type_address",
                table: "channel_targets");

            migrationBuilder.DropIndex(
                name: "ix_channel_bindings_team_id_target_id",
                table: "channel_bindings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_channel_bindings_kind",
                table: "channel_bindings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_channel_bindings_result",
                table: "channel_bindings");

            migrationBuilder.DropColumn(
                name: "chat_link",
                table: "channel_targets");

            migrationBuilder.DropColumn(
                name: "detached_at",
                table: "channel_targets");

            migrationBuilder.DropColumn(
                name: "cancelled_at",
                table: "channel_bindings");

            migrationBuilder.DropColumn(
                name: "failure_reason",
                table: "channel_bindings");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "channel_bindings");

            migrationBuilder.DropColumn(
                name: "target_id",
                table: "channel_bindings");

            migrationBuilder.CreateIndex(
                name: "ix_channel_targets_type_address",
                table: "channel_targets",
                columns: new[] { "type", "address" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_channel_bindings_team_id",
                table: "channel_bindings",
                column: "team_id");
        }
    }
}
