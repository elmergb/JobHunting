using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobHunting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddUserCareerPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tblUserCareerPreference",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Course = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    ExperienceLevel = table.Column<int>(type: "int", nullable: true),
                    CareerGoals = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Industries = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Roles = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    EmploymentTypes = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    WorkArrangements = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Locations = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SkippedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tblUserCareerPreference", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tblUserCareerPreference_tblUser_UserId",
                        column: x => x.UserId,
                        principalTable: "tblUser",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_tblUserCareerPreference_UserId",
                table: "tblUserCareerPreference",
                column: "UserId",
                unique: true);

            // Existing accounts predate onboarding. Do not interrupt access to existing modules.
            migrationBuilder.Sql("""
                INSERT INTO [tblUserCareerPreference]
                    ([Id], [UserId], [Status], [Course], [ExperienceLevel], [CareerGoals],
                     [Industries], [Roles], [EmploymentTypes], [WorkArrangements], [Locations],
                     [CreatedAt], [UpdatedAt], [CompletedAt], [SkippedAt])
                SELECT NEWID(), u.[Id], 2, NULL, NULL, N'[]', N'[]', N'[]', N'[]', N'[]', N'[]',
                       SYSUTCDATETIME(), SYSUTCDATETIME(), NULL, SYSUTCDATETIME()
                FROM [tblUser] AS u
                WHERE NOT EXISTS (
                    SELECT 1 FROM [tblUserCareerPreference] AS p WHERE p.[UserId] = u.[Id]
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tblUserCareerPreference");
        }
    }
}
