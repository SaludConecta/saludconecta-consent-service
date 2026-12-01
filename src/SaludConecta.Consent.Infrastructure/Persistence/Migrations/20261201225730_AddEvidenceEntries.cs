using System;
using Microsoft.EntityFrameworkCore.Migrations;
using SaludConecta.Consent.Infrastructure.Persistence;

#nullable disable

namespace SaludConecta.Consent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEvidenceEntries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "evidence_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    chain_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    sequence = table.Column<long>(type: "bigint", nullable: false),
                    content_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    previous_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    signature = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    signing_key_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    anchor_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_evidence_entries", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_evidence_entries_anchor_id",
                table: "evidence_entries",
                column: "anchor_id");

            migrationBuilder.CreateIndex(
                name: "ix_evidence_entries_chain_key_sequence",
                table: "evidence_entries",
                columns: new[] { "chain_key", "sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_evidence_entries_created_at",
                table: "evidence_entries",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_evidence_entries_subject_type_subject_id",
                table: "evidence_entries",
                columns: new[] { "subject_type", "subject_id" },
                unique: true);

            migrationBuilder.Sql(AppendOnlySql.CreateRejectFunction);
            migrationBuilder.Sql(AppendOnlySql.ProtectEvidenceEntries);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(AppendOnlySql.UnprotectEvidenceEntries);
            migrationBuilder.Sql(AppendOnlySql.DropRejectFunction);

            migrationBuilder.DropTable(
                name: "evidence_entries");
        }
    }
}
