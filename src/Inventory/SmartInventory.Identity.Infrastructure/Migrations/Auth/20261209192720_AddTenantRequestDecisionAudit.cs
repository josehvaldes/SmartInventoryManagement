using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartInventory.Identity.Infrastructure.Migrations.Auth
{
    /// <inheritdoc />
    public partial class AddTenantRequestDecisionAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                schema: "Auth",
                table: "TenantRequests",
                type: "datetime2",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AddColumn<DateTime>(
                name: "DecidedAt",
                schema: "Auth",
                table: "TenantRequests",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DecidedBy",
                schema: "Auth",
                table: "TenantRequests",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DecidedById",
                schema: "Auth",
                table: "TenantRequests",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DecisionReason",
                schema: "Auth",
                table: "TenantRequests",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreatedAt",
                schema: "Auth",
                table: "TenantRequests");

            migrationBuilder.DropColumn(
                name: "DecidedAt",
                schema: "Auth",
                table: "TenantRequests");

            migrationBuilder.DropColumn(
                name: "DecidedBy",
                schema: "Auth",
                table: "TenantRequests");

            migrationBuilder.DropColumn(
                name: "DecidedById",
                schema: "Auth",
                table: "TenantRequests");

            migrationBuilder.DropColumn(
                name: "DecisionReason",
                schema: "Auth",
                table: "TenantRequests");
        }
    }
}
