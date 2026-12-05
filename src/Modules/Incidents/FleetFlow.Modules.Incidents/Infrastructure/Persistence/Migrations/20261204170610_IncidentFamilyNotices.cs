using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FleetFlow.Modules.Incidents.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class IncidentFamilyNotices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "incident_family_notices",
                schema: "incidents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    IncidentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    DelayMinutes = table.Column<int>(type: "integer", nullable: true),
                    SentBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_incident_family_notices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_incident_family_notices_incidents_IncidentId",
                        column: x => x.IncidentId,
                        principalSchema: "incidents",
                        principalTable: "incidents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_incident_family_notices_IncidentId_SentAt",
                schema: "incidents",
                table: "incident_family_notices",
                columns: new[] { "IncidentId", "SentAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "incident_family_notices",
                schema: "incidents");
        }
    }
}