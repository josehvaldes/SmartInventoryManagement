using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartInventory.Identity.Infrastructure.Migrations.Auth
{
    /// <inheritdoc />
    public partial class AddCompletedAtAndTenantIdToTenantRequest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedAt",
                schema: "Auth",
                table: "TenantRequests",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                schema: "Auth",
                table: "TenantRequests",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantRequests_TenantId",
                schema: "Auth",
                table: "TenantRequests",
                column: "TenantId");

            migrationBuilder.AddForeignKey(
                name: "FK_TenantRequests_Tenants_TenantId",
                schema: "Auth",
                table: "TenantRequests",
                column: "TenantId",
                principalSchema: "Auth",
                principalTable: "Tenants",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TenantRequests_Tenants_TenantId",
                schema: "Auth",
                table: "TenantRequests");

            migrationBuilder.DropIndex(
                name: "IX_TenantRequests_TenantId",
                schema: "Auth",
                table: "TenantRequests");

            migrationBuilder.DropColumn(
                name: "CompletedAt",
                schema: "Auth",
                table: "TenantRequests");

            migrationBuilder.DropColumn(
                name: "TenantId",
                schema: "Auth",
                table: "TenantRequests");
        }
    }
}
