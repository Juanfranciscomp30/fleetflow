using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FleetFlow.Modules.Billing.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddQuotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_invoices_TenantId_CustomerId_Year_Month",
                schema: "billing",
                table: "invoices");

            migrationBuilder.AddColumn<Guid>(
                name: "QuoteId",
                schema: "billing",
                table: "invoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "quotes",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NumberYear = table.Column<int>(type: "integer", nullable: true),
                    Sequence = table.Column<int>(type: "integer", nullable: true),
                    Number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    ServiceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Origin = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Destination = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Passengers = table.Column<int>(type: "integer", nullable: false),
                    VatRate = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    Subtotal = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    VatAmount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Total = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    ValidUntil = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IssuerName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    IssuerTaxId = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    IssuerAddress = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    IssuerEmail = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    CustomerTaxId = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    CustomerAddress = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CustomerEmail = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    InvoiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    lines = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_quotes", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_invoices_QuoteId",
                schema: "billing",
                table: "invoices",
                column: "QuoteId",
                unique: true,
                filter: "\"QuoteId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_invoices_TenantId_CustomerId_Year_Month",
                schema: "billing",
                table: "invoices",
                columns: new[] { "TenantId", "CustomerId", "Year", "Month" },
                unique: true,
                filter: "\"QuoteId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_quotes_TenantId_CreatedAt",
                schema: "billing",
                table: "quotes",
                columns: new[] { "TenantId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_quotes_TenantId_Number",
                schema: "billing",
                table: "quotes",
                columns: new[] { "TenantId", "Number" },
                unique: true,
                filter: "\"Number\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "quotes",
                schema: "billing");

            migrationBuilder.DropIndex(
                name: "IX_invoices_QuoteId",
                schema: "billing",
                table: "invoices");

            migrationBuilder.DropIndex(
                name: "IX_invoices_TenantId_CustomerId_Year_Month",
                schema: "billing",
                table: "invoices");

            migrationBuilder.DropColumn(
                name: "QuoteId",
                schema: "billing",
                table: "invoices");

            migrationBuilder.CreateIndex(
                name: "IX_invoices_TenantId_CustomerId_Year_Month",
                schema: "billing",
                table: "invoices",
                columns: new[] { "TenantId", "CustomerId", "Year", "Month" },
                unique: true);
        }
    }
}
