using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Seasbroker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AllowUnspecifiedTonnage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_vessels_Dwt",
                table: "vessels");

            migrationBuilder.DropCheckConstraint(
                name: "CK_charter_requests_Capacity",
                table: "charter_requests");

            migrationBuilder.AddCheckConstraint(
                name: "CK_vessels_Dwt",
                table: "vessels",
                sql: "[Dwt] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_charter_requests_Capacity",
                table: "charter_requests",
                sql: "[RequiredCapacity] >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_vessels_Dwt",
                table: "vessels");

            migrationBuilder.DropCheckConstraint(
                name: "CK_charter_requests_Capacity",
                table: "charter_requests");

            migrationBuilder.AddCheckConstraint(
                name: "CK_vessels_Dwt",
                table: "vessels",
                sql: "[Dwt] > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_charter_requests_Capacity",
                table: "charter_requests",
                sql: "[RequiredCapacity] > 0");
        }
    }
}
