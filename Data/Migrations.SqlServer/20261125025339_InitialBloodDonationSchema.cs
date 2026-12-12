using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dugtong.Data.Migrations;

/// <inheritdoc />
public partial class InitialBloodDonationSchema : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "ActiveMode",
            table: "AspNetUsers",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<string>(
            name: "AddressLine",
            table: "AspNetUsers",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<int>(
            name: "City",
            table: "AspNetUsers",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTime>(
            name: "CreatedAt",
            table: "AspNetUsers",
            type: "datetime2",
            nullable: false,
            defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

        migrationBuilder.AddColumn<string>(
            name: "FullName",
            table: "AspNetUsers",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<decimal>(
            name: "Latitude",
            table: "AspNetUsers",
            type: "decimal(8,5)",
            precision: 8,
            scale: 5,
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "LocationUpdatedAt",
            table: "AspNetUsers",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "Longitude",
            table: "AspNetUsers",
            type: "decimal(8,5)",
            precision: 8,
            scale: 5,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "AccountVerifications",
            columns: table => new
            {
                AccountVerificationId = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                AdminId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                DeclaredBloodType = table.Column<int>(type: "int", nullable: false),
                SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                DateVerified = table.Column<DateTime>(type: "datetime2", nullable: true),
                Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AccountVerifications", x => x.AccountVerificationId);
                table.ForeignKey(
                    name: "FK_AccountVerifications_AspNetUsers_AdminId",
                    column: x => x.AdminId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AccountVerifications_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "BloodRequests",
            columns: table => new
            {
                BloodRequestId = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                RequesterId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                PatientInitials = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                BloodType = table.Column<int>(type: "int", nullable: false),
                Hospital = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                City = table.Column<int>(type: "int", nullable: false),
                Latitude = table.Column<decimal>(type: "decimal(8,5)", precision: 8, scale: 5, nullable: false),
                Longitude = table.Column<decimal>(type: "decimal(8,5)", precision: 8, scale: 5, nullable: false),
                IsLocationApproximate = table.Column<bool>(type: "bit", nullable: false),
                UnitsNeeded = table.Column<int>(type: "int", nullable: false),
                Urgency = table.Column<int>(type: "int", nullable: false),
                Deadline = table.Column<DateTime>(type: "datetime2", nullable: false),
                Status = table.Column<int>(type: "int", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BloodRequests", x => x.BloodRequestId);
                table.CheckConstraint("CK_BloodRequest_Units", "[UnitsNeeded] BETWEEN 1 AND 10");
                table.ForeignKey(
                    name: "FK_BloodRequests_AspNetUsers_RequesterId",
                    column: x => x.RequesterId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DonorProfiles",
            columns: table => new
            {
                DonorProfileId = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                BloodType = table.Column<int>(type: "int", nullable: false),
                IsAvailable = table.Column<bool>(type: "bit", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DonorProfiles", x => x.DonorProfileId);
                table.ForeignKey(
                    name: "FK_DonorProfiles_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "VerificationDocuments",
            columns: table => new
            {
                VerificationDocumentId = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                AccountVerificationId = table.Column<int>(type: "int", nullable: false),
                DocumentType = table.Column<int>(type: "int", nullable: false),
                StoredFileName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                OriginalFileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                UploadedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VerificationDocuments", x => x.VerificationDocumentId);
                table.ForeignKey(
                    name: "FK_VerificationDocuments_AccountVerifications_AccountVerificationId",
                    column: x => x.AccountVerificationId,
                    principalTable: "AccountVerifications",
                    principalColumn: "AccountVerificationId",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "DonationHistories",
            columns: table => new
            {
                DonationHistoryId = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                DonorProfileId = table.Column<int>(type: "int", nullable: false),
                BloodRequestId = table.Column<int>(type: "int", nullable: true),
                DonationDate = table.Column<DateOnly>(type: "date", nullable: false),
                DonationType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "Whole Blood"),
                Hospital = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DonationHistories", x => x.DonationHistoryId);
                table.ForeignKey(
                    name: "FK_DonationHistories_BloodRequests_BloodRequestId",
                    column: x => x.BloodRequestId,
                    principalTable: "BloodRequests",
                    principalColumn: "BloodRequestId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_DonationHistories_DonorProfiles_DonorProfileId",
                    column: x => x.DonorProfileId,
                    principalTable: "DonorProfiles",
                    principalColumn: "DonorProfileId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DonationResponses",
            columns: table => new
            {
                DonationResponseId = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                DonorProfileId = table.Column<int>(type: "int", nullable: false),
                BloodRequestId = table.Column<int>(type: "int", nullable: false),
                ResponseStatus = table.Column<int>(type: "int", nullable: false),
                ResponseDate = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DonationResponses", x => x.DonationResponseId);
                table.ForeignKey(
                    name: "FK_DonationResponses_BloodRequests_BloodRequestId",
                    column: x => x.BloodRequestId,
                    principalTable: "BloodRequests",
                    principalColumn: "BloodRequestId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_DonationResponses_DonorProfiles_DonorProfileId",
                    column: x => x.DonorProfileId,
                    principalTable: "DonorProfiles",
                    principalColumn: "DonorProfileId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AccountVerifications_AdminId",
            table: "AccountVerifications",
            column: "AdminId");

        migrationBuilder.CreateIndex(
            name: "IX_AccountVerifications_Status",
            table: "AccountVerifications",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_AccountVerifications_UserId_SubmittedAt",
            table: "AccountVerifications",
            columns: new[] { "UserId", "SubmittedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_BloodRequests_RequesterId",
            table: "BloodRequests",
            column: "RequesterId");

        migrationBuilder.CreateIndex(
            name: "IX_BloodRequests_Status_Deadline",
            table: "BloodRequests",
            columns: new[] { "Status", "Deadline" });

        migrationBuilder.CreateIndex(
            name: "IX_DonationHistories_BloodRequestId",
            table: "DonationHistories",
            column: "BloodRequestId");

        migrationBuilder.CreateIndex(
            name: "IX_DonationHistories_DonorProfileId_DonationDate",
            table: "DonationHistories",
            columns: new[] { "DonorProfileId", "DonationDate" });

        migrationBuilder.CreateIndex(
            name: "IX_DonationResponses_BloodRequestId",
            table: "DonationResponses",
            column: "BloodRequestId");

        migrationBuilder.CreateIndex(
            name: "IX_DonationResponses_DonorProfileId_BloodRequestId",
            table: "DonationResponses",
            columns: new[] { "DonorProfileId", "BloodRequestId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DonorProfiles_IsAvailable_BloodType",
            table: "DonorProfiles",
            columns: new[] { "IsAvailable", "BloodType" });

        migrationBuilder.CreateIndex(
            name: "IX_DonorProfiles_UserId",
            table: "DonorProfiles",
            column: "UserId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_VerificationDocuments_AccountVerificationId",
            table: "VerificationDocuments",
            column: "AccountVerificationId");

        migrationBuilder.CreateIndex(
            name: "IX_VerificationDocuments_StoredFileName",
            table: "VerificationDocuments",
            column: "StoredFileName",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DonationHistories");

        migrationBuilder.DropTable(
            name: "DonationResponses");

        migrationBuilder.DropTable(
            name: "VerificationDocuments");

        migrationBuilder.DropTable(
            name: "BloodRequests");

        migrationBuilder.DropTable(
            name: "DonorProfiles");

        migrationBuilder.DropTable(
            name: "AccountVerifications");

        migrationBuilder.DropColumn(
            name: "ActiveMode",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "AddressLine",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "City",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "CreatedAt",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "FullName",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "Latitude",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "LocationUpdatedAt",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "Longitude",
            table: "AspNetUsers");
    }
}
