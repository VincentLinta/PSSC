using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Housing.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialHousing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "Admission");

            migrationBuilder.EnsureSchema(
                name: "Allocation");

            migrationBuilder.EnsureSchema(
                name: "Occupancy");

            migrationBuilder.CreateTable(
                name: "Applications",
                schema: "Admission",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Phase = table.Column<string>(type: "varchar(24)", unicode: false, maxLength: 24, nullable: false),
                    DossierJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Score = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Applications", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Candidates",
                schema: "Allocation",
                columns: table => new
                {
                    ApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Score = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PreferencesJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Candidates", x => x.ApplicationId);
                });

            migrationBuilder.CreateTable(
                name: "Payments",
                schema: "Allocation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OfferId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    ConfirmedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Payments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Rights",
                schema: "Occupancy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PoolCode = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    StartsOn = table.Column<DateOnly>(type: "date", nullable: false),
                    EndsBefore = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Rights", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Rounds",
                schema: "Allocation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartsOn = table.Column<DateOnly>(type: "date", nullable: false),
                    EndsBefore = table.Column<DateOnly>(type: "date", nullable: false),
                    Phase = table.Column<string>(type: "varchar(24)", unicode: false, maxLength: 24, nullable: false),
                    LedgerJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    FinalizedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Rounds", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Stays",
                schema: "Occupancy",
                columns: table => new
                {
                    AllocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BedCode = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    Room = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    StartsOn = table.Column<DateOnly>(type: "date", nullable: false),
                    EndsBefore = table.Column<DateOnly>(type: "date", nullable: false),
                    PlacedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    HandoverReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReleasedBedCode = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: true),
                    ReleaseReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Revision = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Stays", x => x.AllocationId);
                    table.ForeignKey(
                        name: "FK_Stays_Rights",
                        column: x => x.AllocationId,
                        principalSchema: "Occupancy",
                        principalTable: "Rights",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "UQ_Applications_Round_Student",
                schema: "Admission",
                table: "Applications",
                columns: new[] { "RoundId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_Candidates_Round_Student",
                schema: "Allocation",
                table: "Candidates",
                columns: new[] { "RoundId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Rounds_StartsOn_EndsBefore",
                schema: "Allocation",
                table: "Rounds",
                columns: new[] { "StartsOn", "EndsBefore" });

            migrationBuilder.CreateIndex(
                name: "IX_Stays_BedCode_StartsOn_EndsBefore",
                schema: "Occupancy",
                table: "Stays",
                columns: new[] { "BedCode", "StartsOn", "EndsBefore" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Applications",
                schema: "Admission");

            migrationBuilder.DropTable(
                name: "Candidates",
                schema: "Allocation");

            migrationBuilder.DropTable(
                name: "Payments",
                schema: "Allocation");

            migrationBuilder.DropTable(
                name: "Rounds",
                schema: "Allocation");

            migrationBuilder.DropTable(
                name: "Stays",
                schema: "Occupancy");

            migrationBuilder.DropTable(
                name: "Rights",
                schema: "Occupancy");
        }
    }
}
