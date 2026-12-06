using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobHunting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddJobPostingCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tblJobPosting",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    EmploymentType = table.Column<int>(type: "int", nullable: false),
                    WorkType = table.Column<int>(type: "int", nullable: false),
                    Industry = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    City = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    State = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Country = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    CompensationKind = table.Column<int>(type: "int", nullable: false),
                    CompensationMinimum = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CompensationMaximum = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CompensationFixed = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CompensationAllowance = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CompensationCurrency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: true),
                    CompensationPeriod = table.Column<int>(type: "int", nullable: true),
                    InternshipDurationWeeks = table.Column<int>(type: "int", nullable: true),
                    EligibilityRequirements = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Availability = table.Column<int>(type: "int", nullable: false),
                    PublishedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ClosingAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ApplicationUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    ProviderKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ExternalPostingId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CanonicalUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    LastSeenAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tblJobPosting", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tblJobPosting_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_tblJobPosting_Availability_PublishedAt",
                table: "tblJobPosting",
                columns: new[] { "Availability", "PublishedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_tblJobPosting_ClosingAt",
                table: "tblJobPosting",
                column: "ClosingAt");

            migrationBuilder.CreateIndex(
                name: "IX_tblJobPosting_CompanyId",
                table: "tblJobPosting",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_tblJobPosting_EmploymentType_WorkType",
                table: "tblJobPosting",
                columns: new[] { "EmploymentType", "WorkType" });

            migrationBuilder.CreateIndex(
                name: "IX_tblJobPosting_ProviderKey_ExternalPostingId",
                table: "tblJobPosting",
                columns: new[] { "ProviderKey", "ExternalPostingId" },
                unique: true,
                filter: "[ProviderKey] IS NOT NULL AND [ExternalPostingId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tblJobPosting");
        }
    }
}
