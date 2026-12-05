using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobHunting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CalendarInterviewIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Interview_ScheduledAt_EndAt",
                table: "Interview",
                columns: new[] { "ScheduledAt", "EndAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Interview_ScheduledAt_EndAt",
                table: "Interview");
        }
    }
}
