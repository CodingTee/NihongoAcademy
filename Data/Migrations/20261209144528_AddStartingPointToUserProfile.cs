using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NihongoAcademy.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStartingPointToUserProfile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "StartingPointLevel",
                table: "UserProfiles",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartingPointSetDate",
                table: "UserProfiles",
                type: "datetime2",
                nullable: true);

            // Accounts that already exist have been through setup, so their starting point
            // is treated as decided. Without this they could re-pick once and hand
            // themselves a module entrance they never earned.
            migrationBuilder.Sql(@"
UPDATE UserProfiles
SET StartingPointSetDate = ISNULL(CreatedDate, SYSUTCDATETIME()),
    StartingPointLevel  = CurrentLevel
WHERE StartingPointSetDate IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "StartingPointLevel",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "StartingPointSetDate",
                table: "UserProfiles");
        }
    }
}
