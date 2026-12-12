using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dugtong.Data.Migrations;

/// <inheritdoc />
public partial class AddDirectories : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "BloodBanks",
            columns: table => new
            {
                BloodBankId = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                AddressLine = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                City = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                Latitude = table.Column<decimal>(type: "decimal(8,5)", precision: 8, scale: 5, nullable: false),
                Longitude = table.Column<decimal>(type: "decimal(8,5)", precision: 8, scale: 5, nullable: false),
                Phone = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                Hours = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BloodBanks", x => x.BloodBankId);
            });

        migrationBuilder.CreateTable(
            name: "BloodDrives",
            columns: table => new
            {
                BloodDriveId = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                Organizer = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                Venue = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                City = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                Latitude = table.Column<decimal>(type: "decimal(8,5)", precision: 8, scale: 5, nullable: false),
                Longitude = table.Column<decimal>(type: "decimal(8,5)", precision: 8, scale: 5, nullable: false),
                StartsAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                EndsAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                Details = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BloodDrives", x => x.BloodDriveId);
            });

        migrationBuilder.CreateTable(
            name: "Stories",
            columns: table => new
            {
                StoryId = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                Body = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: false),
                PhotoKey = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                IsPublished = table.Column<bool>(type: "bit", nullable: false),
                PublishedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Stories", x => x.StoryId);
            });

        migrationBuilder.CreateIndex(
            name: "IX_BloodBanks_City",
            table: "BloodBanks",
            column: "City");

        migrationBuilder.CreateIndex(
            name: "IX_BloodDrives_EndsAt",
            table: "BloodDrives",
            column: "EndsAt");

        migrationBuilder.CreateIndex(
            name: "IX_Stories_IsPublished_PublishedAt",
            table: "Stories",
            columns: new[] { "IsPublished", "PublishedAt" });

        // Starting blood banks from OpenStreetMap (© OpenStreetMap contributors, ODbL 1.0); admins maintain them from here.
        migrationBuilder.InsertData(
            table: "BloodBanks",
            columns: new[] { "Name", "AddressLine", "City", "Latitude", "Longitude", "Phone", "Hours", "CreatedAt", "UpdatedAt" },
            values: new object[,]
            {
                { "Philippine Blood Center", null, "Quezon City", 14.64730m, 121.04337m, null, null, new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc) },
                { "Philippine National Red Cross Muntinlupa Chapter", "Prime Street", "Muntinlupa", 14.42821m, 121.02668m, null, null, new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc) },
                { "Red Cross Blood Bank", "General Luna Street", "Manila", 14.58798m, 120.97617m, null, null, new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc) },
                { "Valenzuela City Blood Bank and Volunteer Center", null, "Valenzuela", 14.69335m, 120.96891m, null, null, new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc) }
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "BloodBanks");

        migrationBuilder.DropTable(
            name: "BloodDrives");

        migrationBuilder.DropTable(
            name: "Stories");
    }
}
