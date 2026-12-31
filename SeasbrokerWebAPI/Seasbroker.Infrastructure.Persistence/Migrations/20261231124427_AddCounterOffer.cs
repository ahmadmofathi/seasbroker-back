using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Seasbroker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCounterOffer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CounterDailyRate",
                table: "charter_quotations",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CounterDemobilizationCost",
                table: "charter_quotations",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CounterMobilizationCost",
                table: "charter_quotations",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CounterNotes",
                table: "charter_quotations",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CounterTotalCost",
                table: "charter_quotations",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CounteredAt",
                table: "charter_quotations",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CounterDailyRate",
                table: "charter_quotations");

            migrationBuilder.DropColumn(
                name: "CounterDemobilizationCost",
                table: "charter_quotations");

            migrationBuilder.DropColumn(
                name: "CounterMobilizationCost",
                table: "charter_quotations");

            migrationBuilder.DropColumn(
                name: "CounterNotes",
                table: "charter_quotations");

            migrationBuilder.DropColumn(
                name: "CounterTotalCost",
                table: "charter_quotations");

            migrationBuilder.DropColumn(
                name: "CounteredAt",
                table: "charter_quotations");
        }
    }
}
