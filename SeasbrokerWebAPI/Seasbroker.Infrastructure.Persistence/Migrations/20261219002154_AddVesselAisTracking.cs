using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Seasbroker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddVesselAisTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "CourseDegrees",
                table: "vessels",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                table: "vessels",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                table: "vessels",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mmsi",
                table: "vessels",
                type: "nvarchar(9)",
                maxLength: 9,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PositionAt",
                table: "vessels",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "SpeedKnots",
                table: "vessels",
                type: "float",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_vessels_Mmsi",
                table: "vessels",
                column: "Mmsi",
                unique: true,
                filter: "[Mmsi] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_vessels_Mmsi",
                table: "vessels");

            migrationBuilder.DropColumn(
                name: "CourseDegrees",
                table: "vessels");

            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "vessels");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "vessels");

            migrationBuilder.DropColumn(
                name: "Mmsi",
                table: "vessels");

            migrationBuilder.DropColumn(
                name: "PositionAt",
                table: "vessels");

            migrationBuilder.DropColumn(
                name: "SpeedKnots",
                table: "vessels");
        }
    }
}
