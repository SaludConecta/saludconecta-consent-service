using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SaludConecta.Consent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEmergencyAccesses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "emergency_accesses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    patient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    professional_id = table.Column<Guid>(type: "uuid", nullable: false),
                    establishment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    justification = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    scope = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    review_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reviewed_by = table.Column<Guid>(type: "uuid", nullable: true),
                    reviewed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    review_observation = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_emergency_accesses", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_emergency_accesses_establishment_id_review_status",
                table: "emergency_accesses",
                columns: new[] { "establishment_id", "review_status" });

            migrationBuilder.CreateIndex(
                name: "ix_emergency_accesses_professional_id_patient_id_ends_at",
                table: "emergency_accesses",
                columns: new[] { "professional_id", "patient_id", "ends_at" });

            migrationBuilder.CreateIndex(
                name: "ix_emergency_accesses_professional_id_starts_at",
                table: "emergency_accesses",
                columns: new[] { "professional_id", "starts_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "emergency_accesses");
        }
    }
}
