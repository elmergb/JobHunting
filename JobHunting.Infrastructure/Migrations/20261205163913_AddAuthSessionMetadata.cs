using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobHunting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAuthSessionMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LastActiveAt",
                table: "tblAuthSession",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UserAgent",
                table: "tblAuthSession",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_tblAuthSession_UserId_RevokedAt_ExpiresAt",
                table: "tblAuthSession",
                columns: new[] { "UserId", "RevokedAt", "ExpiresAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_tblAuthSession_UserId_RevokedAt_ExpiresAt",
                table: "tblAuthSession");

            migrationBuilder.DropColumn(
                name: "LastActiveAt",
                table: "tblAuthSession");

            migrationBuilder.DropColumn(
                name: "UserAgent",
                table: "tblAuthSession");
        }
    }
}
