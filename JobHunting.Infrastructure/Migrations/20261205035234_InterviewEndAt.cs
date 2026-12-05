using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobHunting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InterviewEndAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "EndAt",
                table: "Interview",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));
            migrationBuilder.Sql(@"UPDATE [Interview] SET [EndAt] = DATEADD(second, DATEDIFF(second, CAST('00:00:00' AS time), [Duration]), [ScheduledAt]);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EndAt",
                table: "Interview");
        }
    }
}
