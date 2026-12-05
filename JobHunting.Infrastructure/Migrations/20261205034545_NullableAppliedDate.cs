using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobHunting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class NullableAppliedDate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LegacyAppliedDate",
                table: "JobApplications",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "AppliedDate",
                table: "JobApplications",
                type: "datetime2",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "datetime2");

            migrationBuilder.Sql(@"
UPDATE [JobApplications]
SET [LegacyAppliedDate] = [AppliedDate], [AppliedDate] = NULL
WHERE [Status] = 0
  AND NOT EXISTS (SELECT 1 FROM [StatusChange] AS h
                  WHERE h.[ApplicationId] = [JobApplications].[Id] AND h.[ToStatus] = 1);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"UPDATE [JobApplications] SET [AppliedDate] = [LegacyAppliedDate] WHERE [AppliedDate] IS NULL AND [LegacyAppliedDate] IS NOT NULL;");
            migrationBuilder.AlterColumn<DateTime>(
                name: "AppliedDate",
                table: "JobApplications",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                oldClrType: typeof(DateTime),
                oldType: "datetime2",
                oldNullable: true);
            migrationBuilder.DropColumn(name: "LegacyAppliedDate", table: "JobApplications");
        }
    }
}
