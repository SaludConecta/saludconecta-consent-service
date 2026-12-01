using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SaludConecta.Consent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UseExplicitKeyColumnNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "id",
                table: "notifications",
                newName: "notification_id");

            migrationBuilder.RenameColumn(
                name: "id",
                table: "emergency_accesses",
                newName: "emergency_access_id");

            migrationBuilder.RenameColumn(
                name: "token",
                table: "device_registrations",
                newName: "device_token");

            migrationBuilder.RenameColumn(
                name: "id",
                table: "anchors",
                newName: "anchor_id");

            migrationBuilder.RenameColumn(
                name: "id",
                table: "access_requests",
                newName: "request_id");

            migrationBuilder.RenameColumn(
                name: "id",
                table: "access_records",
                newName: "record_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "notification_id",
                table: "notifications",
                newName: "id");

            migrationBuilder.RenameColumn(
                name: "emergency_access_id",
                table: "emergency_accesses",
                newName: "id");

            migrationBuilder.RenameColumn(
                name: "device_token",
                table: "device_registrations",
                newName: "token");

            migrationBuilder.RenameColumn(
                name: "anchor_id",
                table: "anchors",
                newName: "id");

            migrationBuilder.RenameColumn(
                name: "request_id",
                table: "access_requests",
                newName: "id");

            migrationBuilder.RenameColumn(
                name: "record_id",
                table: "access_records",
                newName: "id");
        }
    }
}
