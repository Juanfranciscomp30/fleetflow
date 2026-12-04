using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FleetFlow.Modules.Fleet.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ComplianceDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "compliance_documents",
                schema: "fleet",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    VehicleId = table.Column<Guid>(type: "uuid", nullable: true),
                    DriverUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Reference = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    ExpiresOn = table.Column<DateOnly>(type: "date", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_compliance_documents", x => x.Id);
                    table.CheckConstraint("ck_compliance_documents_one_holder", "(\"VehicleId\" IS NULL) <> (\"DriverUserId\" IS NULL)");
                });

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "fleet",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    content = table.Column<string>(type: "jsonb", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    error = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox_messages", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_compliance_documents_ExpiresOn",
                schema: "fleet",
                table: "compliance_documents",
                column: "ExpiresOn",
                filter: "\"DeletedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "ux_compliance_documents_driver_type",
                schema: "fleet",
                table: "compliance_documents",
                columns: new[] { "TenantId", "Type", "DriverUserId" },
                unique: true,
                filter: "\"DeletedAt\" IS NULL AND \"DriverUserId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_compliance_documents_vehicle_type",
                schema: "fleet",
                table: "compliance_documents",
                columns: new[] { "TenantId", "Type", "VehicleId" },
                unique: true,
                filter: "\"DeletedAt\" IS NULL AND \"VehicleId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_messages_pending",
                schema: "fleet",
                table: "outbox_messages",
                column: "occurred_at",
                filter: "processed_at IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "compliance_documents",
                schema: "fleet");

            migrationBuilder.DropTable(
                name: "outbox_messages",
                schema: "fleet");
        }
    }
}
