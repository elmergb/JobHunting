using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobHunting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddApplicationLocationOverride : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApplicationLocationCity",
                table: "JobApplications",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ApplicationLocationCountry",
                table: "JobApplications",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ApplicationLocationIsRemote",
                table: "JobApplications",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ApplicationLocationState",
                table: "JobApplications",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ApplicationLocationCity",
                table: "JobApplications");

            migrationBuilder.DropColumn(
                name: "ApplicationLocationCountry",
                table: "JobApplications");

            migrationBuilder.DropColumn(
                name: "ApplicationLocationIsRemote",
                table: "JobApplications");

            migrationBuilder.DropColumn(
                name: "ApplicationLocationState",
                table: "JobApplications");
        }
    }
}
