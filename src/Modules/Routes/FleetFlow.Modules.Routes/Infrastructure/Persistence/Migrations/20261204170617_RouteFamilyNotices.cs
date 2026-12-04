using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FleetFlow.Modules.Routes.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RouteFamilyNotices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "route_family_notices",
                schema: "routes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    RouteId = table.Column<Guid>(type: "uuid", nullable: false),
                    IncidentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    DelayMinutes = table.Column<int>(type: "integer", nullable: true),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_route_family_notices", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_route_family_notices_IncidentId",
                schema: "routes",
                table: "route_family_notices",
                column: "IncidentId");

            migrationBuilder.CreateIndex(
                name: "IX_route_family_notices_RouteId_At",
                schema: "routes",
                table: "route_family_notices",
                columns: new[] { "RouteId", "At" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "route_family_notices",
                schema: "routes");
        }
    }
}