using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartInventory.Identity.Infrastructure.Migrations.Auth
{
    /// <inheritdoc />
    public partial class AddTenantInvitation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "InvitationCode",
                schema: "Auth",
                table: "TenantRequests");

            migrationBuilder.CreateTable(
                name: "TenantInvitations",
                schema: "Auth",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvitationCodeHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AcceptedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantInvitations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantInvitations_TenantRequests_TenantRequestId",
                        column: x => x.TenantRequestId,
                        principalSchema: "Auth",
                        principalTable: "TenantRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TenantInvitations_InvitationCodeHash",
                schema: "Auth",
                table: "TenantInvitations",
                column: "InvitationCodeHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantInvitations_TenantRequestId",
                schema: "Auth",
                table: "TenantInvitations",
                column: "TenantRequestId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TenantInvitations",
                schema: "Auth");

            migrationBuilder.AddColumn<string>(
                name: "InvitationCode",
                schema: "Auth",
                table: "TenantRequests",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: false,
                defaultValue: "");
        }
    }
}
