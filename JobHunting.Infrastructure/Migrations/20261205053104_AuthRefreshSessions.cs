using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobHunting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AuthRefreshSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RefreshToken",
                table: "tblUser");

            migrationBuilder.DropColumn(
                name: "RefreshTokenExpiry",
                table: "tblUser");

            migrationBuilder.CreateTable(
                name: "tblAuthSession",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RevokedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tblAuthSession", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tblAuthSession_tblUser_UserId",
                        column: x => x.UserId,
                        principalTable: "tblUser",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tblRefreshToken",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TokenHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ConsumedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReplacedByTokenId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tblRefreshToken", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tblRefreshToken_tblAuthSession_SessionId",
                        column: x => x.SessionId,
                        principalTable: "tblAuthSession",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_tblAuthSession_UserId",
                table: "tblAuthSession",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_tblRefreshToken_SessionId",
                table: "tblRefreshToken",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_tblRefreshToken_TokenHash",
                table: "tblRefreshToken",
                column: "TokenHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tblRefreshToken");

            migrationBuilder.DropTable(
                name: "tblAuthSession");

            migrationBuilder.AddColumn<string>(
                name: "RefreshToken",
                table: "tblUser",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RefreshTokenExpiry",
                table: "tblUser",
                type: "datetime2",
                nullable: true);
        }
    }
}
