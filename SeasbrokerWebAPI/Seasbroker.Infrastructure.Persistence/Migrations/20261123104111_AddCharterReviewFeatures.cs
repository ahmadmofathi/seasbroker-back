using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Seasbroker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCharterReviewFeatures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ClassSociety",
                table: "vessels",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CrewCount",
                table: "vessels",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SpecsJson",
                table: "vessels",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "YearBuilt",
                table: "vessels",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompanyName",
                table: "users",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Country",
                table: "users",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "JobRole",
                table: "users",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProjectField",
                table: "users",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "charter_messages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuotationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Body = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Created = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Updated = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_charter_messages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "vessel_documents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VesselId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ExpiresOn = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReminderSentAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Created = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Updated = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vessel_documents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_vessel_documents_vessels_VesselId",
                        column: x => x.VesselId,
                        principalTable: "vessels",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_charter_messages_QuotationId",
                table: "charter_messages",
                column: "QuotationId");

            migrationBuilder.CreateIndex(
                name: "IX_vessel_documents_VesselId",
                table: "vessel_documents",
                column: "VesselId");
        
            // Free-typed countries ("Egypt", "EGYPT", "egy") become ISO codes so filtering works; unknown spellings are left for the owner to re-pick.
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'EG' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'egypt',N'egy',N'eg',N'مصر');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'EG' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'egypt',N'egy',N'eg',N'مصر');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'SA' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'saudi arabia',N'ksa',N'saudi',N'السعودية');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'SA' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'saudi arabia',N'ksa',N'saudi',N'السعودية');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'AE' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'uae',N'united arab emirates',N'الإمارات');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'AE' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'uae',N'united arab emirates',N'الإمارات');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'KW' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'kuwait');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'KW' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'kuwait');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'QA' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'qatar');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'QA' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'qatar');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'BH' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'bahrain');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'BH' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'bahrain');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'OM' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'oman');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'OM' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'oman');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'JO' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'jordan');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'JO' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'jordan');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'LB' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'lebanon');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'LB' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'lebanon');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'IQ' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'iraq');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'IQ' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'iraq');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'LY' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'libya');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'LY' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'libya');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'TN' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'tunisia');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'TN' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'tunisia');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'DZ' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'algeria');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'DZ' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'algeria');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'MA' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'morocco');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'MA' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'morocco');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'SD' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'sudan');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'SD' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'sudan');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'TR' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'turkey',N'turkiye');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'TR' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'turkey',N'turkiye');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'GR' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'greece');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'GR' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'greece');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'CY' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'cyprus');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'CY' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'cyprus');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'MT' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'malta');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'MT' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'malta');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'IT' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'italy');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'IT' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'italy');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'ES' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'spain');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'ES' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'spain');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'FR' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'france');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'FR' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'france');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'DE' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'germany');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'DE' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'germany');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'GB' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'uk',N'united kingdom',N'england',N'great britain');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'GB' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'uk',N'united kingdom',N'england',N'great britain');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'NL' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'netherlands',N'holland');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'NL' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'netherlands',N'holland');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'NO' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'norway');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'NO' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'norway');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'DK' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'denmark');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'DK' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'denmark');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'US' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'usa',N'us',N'united states',N'united states of america');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'US' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'usa',N'us',N'united states',N'united states of america');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'IN' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'india');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'IN' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'india');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'PK' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'pakistan');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'PK' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'pakistan');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'CN' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'china');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'CN' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'china');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'SG' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'singapore');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'SG' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'singapore');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'NG' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'nigeria');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'NG' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'nigeria');");
            migrationBuilder.Sql(@"UPDATE companies SET Country = 'ZA' WHERE LOWER(LTRIM(RTRIM(Country))) IN (N'south africa');");
            migrationBuilder.Sql(@"UPDATE vessels SET FlagCountry = 'ZA' WHERE LOWER(LTRIM(RTRIM(FlagCountry))) IN (N'south africa');");

            // Requests used to read "QuotationSent" the moment a quotation was requested; fix those still waiting on the owner.
            migrationBuilder.Sql(@"UPDATE r SET r.Status = 'QuotationRequested'
                FROM charter_requests r
                WHERE r.Status = 'QuotationSent'
                  AND EXISTS (SELECT 1 FROM charter_quotations q WHERE q.CharterRequestId = r.Id AND q.Status = 'Requested')
                  AND NOT EXISTS (SELECT 1 FROM charter_quotations q WHERE q.CharterRequestId = r.Id AND q.Status = 'Submitted');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "charter_messages");

            migrationBuilder.DropTable(
                name: "vessel_documents");

            migrationBuilder.DropColumn(
                name: "ClassSociety",
                table: "vessels");

            migrationBuilder.DropColumn(
                name: "CrewCount",
                table: "vessels");

            migrationBuilder.DropColumn(
                name: "SpecsJson",
                table: "vessels");

            migrationBuilder.DropColumn(
                name: "YearBuilt",
                table: "vessels");

            migrationBuilder.DropColumn(
                name: "CompanyName",
                table: "users");

            migrationBuilder.DropColumn(
                name: "Country",
                table: "users");

            migrationBuilder.DropColumn(
                name: "JobRole",
                table: "users");

            migrationBuilder.DropColumn(
                name: "ProjectField",
                table: "users");
        }
    }
}
