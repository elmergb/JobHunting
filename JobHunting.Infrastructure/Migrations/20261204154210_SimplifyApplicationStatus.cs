using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobHunting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SimplifyApplicationStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FromClosureReason",
                table: "StatusChange",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LegacyFromStatus",
                table: "StatusChange",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LegacyToStatus",
                table: "StatusChange",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ToClosureReason",
                table: "StatusChange",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ClosureReason",
                table: "JobApplications",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LegacyStatus",
                table: "JobApplications",
                type: "int",
                nullable: true);

            // Keep the original numeric values for an exact rollback of pre-migration rows.
            migrationBuilder.Sql(@"
UPDATE [JobApplications]
SET [LegacyStatus] = [Status],
    [ClosureReason] = CASE [Status] WHEN 6 THEN 0 WHEN 7 THEN 1 WHEN 8 THEN 2 WHEN 9 THEN 3 ELSE NULL END,
    [Status] = CASE WHEN [Status] IN (2, 3, 4) THEN 2 WHEN [Status] = 5 THEN 3 WHEN [Status] IN (6, 7, 8, 9) THEN 4 ELSE [Status] END;
UPDATE [StatusChange]
SET [LegacyFromStatus] = [FromStatus], [LegacyToStatus] = [ToStatus],
    [FromClosureReason] = CASE [FromStatus] WHEN 6 THEN 0 WHEN 7 THEN 1 WHEN 8 THEN 2 WHEN 9 THEN 3 ELSE NULL END,
    [ToClosureReason] = CASE [ToStatus] WHEN 6 THEN 0 WHEN 7 THEN 1 WHEN 8 THEN 2 WHEN 9 THEN 3 ELSE NULL END,
    [FromStatus] = CASE WHEN [FromStatus] IN (2, 3, 4) THEN 2 WHEN [FromStatus] = 5 THEN 3 WHEN [FromStatus] IN (6, 7, 8, 9) THEN 4 ELSE [FromStatus] END,
    [ToStatus] = CASE WHEN [ToStatus] IN (2, 3, 4) THEN 2 WHEN [ToStatus] = 5 THEN 3 WHEN [ToStatus] IN (6, 7, 8, 9) THEN 4 ELSE [ToStatus] END;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE [JobApplications]
SET [Status] = COALESCE([LegacyStatus], CASE [Status] WHEN 3 THEN 5 WHEN 4 THEN COALESCE([ClosureReason] + 6, 9) ELSE [Status] END);
UPDATE [StatusChange]
SET [FromStatus] = COALESCE([LegacyFromStatus], CASE [FromStatus] WHEN 3 THEN 5 WHEN 4 THEN COALESCE([FromClosureReason] + 6, 9) ELSE [FromStatus] END),
    [ToStatus] = COALESCE([LegacyToStatus], CASE [ToStatus] WHEN 3 THEN 5 WHEN 4 THEN COALESCE([ToClosureReason] + 6, 9) ELSE [ToStatus] END);");
            migrationBuilder.DropColumn(
                name: "FromClosureReason",
                table: "StatusChange");

            migrationBuilder.DropColumn(
                name: "LegacyFromStatus",
                table: "StatusChange");

            migrationBuilder.DropColumn(
                name: "LegacyToStatus",
                table: "StatusChange");

            migrationBuilder.DropColumn(
                name: "ToClosureReason",
                table: "StatusChange");

            migrationBuilder.DropColumn(
                name: "ClosureReason",
                table: "JobApplications");

            migrationBuilder.DropColumn(
                name: "LegacyStatus",
                table: "JobApplications");
        }
    }
}
