using System;
using Microsoft.EntityFrameworkCore.Migrations;
using SaludConecta.Consent.Infrastructure.Persistence;

#nullable disable

namespace SaludConecta.Consent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAuditAndDeactivations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "access_records",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    patient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    establishment_id = table.Column<Guid>(type: "uuid", nullable: true),
                    category = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    resource_description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    resource_ids = table.Column<string>(type: "jsonb", nullable: false),
                    legal_basis = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    consent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    emergency_access_id = table.Column<Guid>(type: "uuid", nullable: true),
                    accessed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_access_records", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "professional_deactivations",
                columns: table => new
                {
                    professional_id = table.Column<Guid>(type: "uuid", nullable: false),
                    establishment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    deactivated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_professional_deactivations", x => x.professional_id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_access_records_actor_id",
                table: "access_records",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "ix_access_records_patient_id_accessed_at",
                table: "access_records",
                columns: new[] { "patient_id", "accessed_at" });

            migrationBuilder.Sql(AppendOnlySql.Protect("access_records"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(AppendOnlySql.Unprotect("access_records"));

            migrationBuilder.DropTable(
                name: "access_records");

            migrationBuilder.DropTable(
                name: "professional_deactivations");
        }
    }
}
