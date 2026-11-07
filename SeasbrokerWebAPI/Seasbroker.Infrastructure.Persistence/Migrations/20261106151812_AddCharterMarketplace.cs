using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Seasbroker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCharterMarketplace : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApprovalStatus",
                table: "vessels",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Approved");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "vessels",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DailyRate",
                table: "vessels",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DemobilizationCost",
                table: "vessels",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MobilizationCost",
                table: "vessels",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OperatingArea",
                table: "vessels",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DisplayName",
                table: "users",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "charter_requests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReferenceNumber = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ClientUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Area = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    VesselType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DurationDays = table.Column<int>(type: "int", nullable: false),
                    RequiredCapacity = table.Column<double>(type: "float", nullable: false),
                    StartDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AdditionalRequirements = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MatchedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Created = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Updated = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_charter_requests", x => x.Id);
                    table.CheckConstraint("CK_charter_requests_Capacity", "[RequiredCapacity] > 0");
                    table.CheckConstraint("CK_charter_requests_Duration", "[DurationDays] > 0");
                });

            migrationBuilder.CreateTable(
                name: "companies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContactEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Country = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ApprovalStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RejectionReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Created = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Updated = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_companies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "vessel_images",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VesselId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    Created = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Updated = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vessel_images", x => x.Id);
                    table.ForeignKey(
                        name: "FK_vessel_images_vessels_VesselId",
                        column: x => x.VesselId,
                        principalTable: "vessels",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "charter_match_results",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CharterRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VesselId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Rank = table.Column<int>(type: "int", nullable: false),
                    Score = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    Explanation = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ScoreBreakdown = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DailyRate = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DurationDays = table.Column<int>(type: "int", nullable: false),
                    TotalRentalCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MobilizationCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DemobilizationCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    EstimatedTotalCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Created = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Updated = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_charter_match_results", x => x.Id);
                    table.ForeignKey(
                        name: "FK_charter_match_results_charter_requests_CharterRequestId",
                        column: x => x.CharterRequestId,
                        principalTable: "charter_requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_charter_match_results_vessels_VesselId",
                        column: x => x.VesselId,
                        principalTable: "vessels",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "charter_quotations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CharterRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VesselId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MatchResultId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DailyRate = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DurationDays = table.Column<int>(type: "int", nullable: false),
                    TotalRentalCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MobilizationCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DemobilizationCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    EstimatedTotalCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    ValidUntil = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RespondedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Created = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Updated = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_charter_quotations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_charter_quotations_charter_requests_CharterRequestId",
                        column: x => x.CharterRequestId,
                        principalTable: "charter_requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_charter_quotations_vessels_VesselId",
                        column: x => x.VesselId,
                        principalTable: "vessels",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "charter_bookings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReferenceNumber = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CharterRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuotationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VesselId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    EstimatedTotalCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    CancelledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CancelledBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CancellationReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CancellationFee = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    Created = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Updated = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_charter_bookings", x => x.Id);
                    table.CheckConstraint("CK_charter_bookings_Dates", "[EndDate] > [StartDate]");
                    table.ForeignKey(
                        name: "FK_charter_bookings_charter_quotations_QuotationId",
                        column: x => x.QuotationId,
                        principalTable: "charter_quotations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_charter_bookings_charter_requests_CharterRequestId",
                        column: x => x.CharterRequestId,
                        principalTable: "charter_requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_charter_bookings_vessels_VesselId",
                        column: x => x.VesselId,
                        principalTable: "vessels",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_vessels_CompanyId",
                table: "vessels",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_charter_bookings_CharterRequestId",
                table: "charter_bookings",
                column: "CharterRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_charter_bookings_ClientUserId",
                table: "charter_bookings",
                column: "ClientUserId");

            migrationBuilder.CreateIndex(
                name: "IX_charter_bookings_CompanyId",
                table: "charter_bookings",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_charter_bookings_QuotationId",
                table: "charter_bookings",
                column: "QuotationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_charter_bookings_ReferenceNumber",
                table: "charter_bookings",
                column: "ReferenceNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_charter_bookings_Vessel_Dates",
                table: "charter_bookings",
                columns: new[] { "VesselId", "StartDate", "EndDate" });

            migrationBuilder.CreateIndex(
                name: "IX_charter_match_results_RequestId",
                table: "charter_match_results",
                column: "CharterRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_charter_match_results_VesselId",
                table: "charter_match_results",
                column: "VesselId");

            migrationBuilder.CreateIndex(
                name: "IX_charter_quotations_CompanyId",
                table: "charter_quotations",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_charter_quotations_Request_Vessel_Live",
                table: "charter_quotations",
                columns: new[] { "CharterRequestId", "VesselId" },
                unique: true,
                filter: "[Status] IN ('Requested','Submitted','Accepted')");

            migrationBuilder.CreateIndex(
                name: "IX_charter_quotations_RequestId",
                table: "charter_quotations",
                column: "CharterRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_charter_quotations_Status",
                table: "charter_quotations",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_charter_quotations_VesselId",
                table: "charter_quotations",
                column: "VesselId");

            migrationBuilder.CreateIndex(
                name: "IX_charter_requests_ClientUserId",
                table: "charter_requests",
                column: "ClientUserId");

            migrationBuilder.CreateIndex(
                name: "IX_charter_requests_ReferenceNumber",
                table: "charter_requests",
                column: "ReferenceNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_charter_requests_Status",
                table: "charter_requests",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_companies_ApprovalStatus",
                table: "companies",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_companies_OwnerUserId",
                table: "companies",
                column: "OwnerUserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_vessel_images_VesselId",
                table: "vessel_images",
                column: "VesselId");

            migrationBuilder.AddForeignKey(
                name: "FK_vessels_companies_CompanyId",
                table: "vessels",
                column: "CompanyId",
                principalTable: "companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_vessels_companies_CompanyId",
                table: "vessels");

            migrationBuilder.DropTable(
                name: "charter_bookings");

            migrationBuilder.DropTable(
                name: "charter_match_results");

            migrationBuilder.DropTable(
                name: "companies");

            migrationBuilder.DropTable(
                name: "vessel_images");

            migrationBuilder.DropTable(
                name: "charter_quotations");

            migrationBuilder.DropTable(
                name: "charter_requests");

            migrationBuilder.DropIndex(
                name: "IX_vessels_CompanyId",
                table: "vessels");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "vessels");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "vessels");

            migrationBuilder.DropColumn(
                name: "DailyRate",
                table: "vessels");

            migrationBuilder.DropColumn(
                name: "DemobilizationCost",
                table: "vessels");

            migrationBuilder.DropColumn(
                name: "MobilizationCost",
                table: "vessels");

            migrationBuilder.DropColumn(
                name: "OperatingArea",
                table: "vessels");

            migrationBuilder.DropColumn(
                name: "DisplayName",
                table: "users");
        }
    }
}
