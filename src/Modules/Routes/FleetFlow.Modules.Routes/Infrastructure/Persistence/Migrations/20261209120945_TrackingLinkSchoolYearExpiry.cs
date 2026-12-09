using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FleetFlow.Modules.Routes.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TrackingLinkSchoolYearExpiry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ExpiresAt",
                schema: "routes",
                table: "passenger_tracking_links",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            // Spec 028: los enlaces que ya existen caducan al acabar el curso en que se crearon
            // (las 00:00 de Madrid del 1 de julio siguiente; julio y agosto ya son del curso siguiente).
            migrationBuilder.Sql("""
                UPDATE routes.passenger_tracking_links
                SET "ExpiresAt" = make_timestamptz(
                    CAST(EXTRACT(YEAR FROM "CreatedAt" AT TIME ZONE 'Europe/Madrid') AS integer)
                        + CASE WHEN EXTRACT(MONTH FROM "CreatedAt" AT TIME ZONE 'Europe/Madrid') > 6 THEN 1 ELSE 0 END,
                    7, 1, 0, 0, 0, 'Europe/Madrid');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                schema: "routes",
                table: "passenger_tracking_links");
        }
    }
}
