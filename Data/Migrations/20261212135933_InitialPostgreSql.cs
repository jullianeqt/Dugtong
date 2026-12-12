using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Dugtong.Data.Migrations;

/// <inheritdoc />
public partial class _20261212135933_InitialPostgreSql : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AspNetRoles",
            columns: table => new
            {
                Id = table.Column<string>(type: "text", nullable: false),
                Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                NormalizedName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUsers",
            columns: table => new
            {
                Id = table.Column<string>(type: "text", nullable: false),
                FullName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                AddressLine = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                City = table.Column<int>(type: "integer", nullable: false),
                ActiveMode = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                Latitude = table.Column<decimal>(type: "numeric(8,5)", precision: 8, scale: 5, nullable: true),
                Longitude = table.Column<decimal>(type: "numeric(8,5)", precision: 8, scale: 5, nullable: true),
                LocationUpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                NormalizedUserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                NormalizedEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmailConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                PasswordHash = table.Column<string>(type: "text", nullable: true),
                SecurityStamp = table.Column<string>(type: "text", nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "text", nullable: true),
                PhoneNumber = table.Column<string>(type: "text", nullable: true),
                PhoneNumberConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                TwoFactorEnabled = table.Column<bool>(type: "boolean", nullable: false),
                LockoutEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LockoutEnabled = table.Column<bool>(type: "boolean", nullable: false),
                AccessFailedCount = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUsers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "BloodBanks",
            columns: table => new
            {
                BloodBankId = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                AddressLine = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                City = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Latitude = table.Column<decimal>(type: "numeric(8,5)", precision: 8, scale: 5, nullable: true),
                Longitude = table.Column<decimal>(type: "numeric(8,5)", precision: 8, scale: 5, nullable: true),
                Phone = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                Hours = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BloodBanks", x => x.BloodBankId);
            });

        migrationBuilder.CreateTable(
            name: "BloodDrives",
            columns: table => new
            {
                BloodDriveId = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                Organizer = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                Venue = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                City = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Latitude = table.Column<decimal>(type: "numeric(8,5)", precision: 8, scale: 5, nullable: false),
                Longitude = table.Column<decimal>(type: "numeric(8,5)", precision: 8, scale: 5, nullable: false),
                StartsAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                EndsAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Details = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BloodDrives", x => x.BloodDriveId);
            });

        migrationBuilder.CreateTable(
            name: "Stories",
            columns: table => new
            {
                StoryId = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                Body = table.Column<string>(type: "character varying(1500)", maxLength: 1500, nullable: false),
                PhotoKey = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                IsPublished = table.Column<bool>(type: "boolean", nullable: false),
                PublishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Stories", x => x.StoryId);
            });

        migrationBuilder.CreateTable(
            name: "AspNetRoleClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                RoleId = table.Column<string>(type: "text", nullable: false),
                ClaimType = table.Column<string>(type: "text", nullable: true),
                ClaimValue = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AccountVerifications",
            columns: table => new
            {
                AccountVerificationId = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                UserId = table.Column<string>(type: "text", nullable: false),
                AdminId = table.Column<string>(type: "text", nullable: true),
                Status = table.Column<int>(type: "integer", nullable: false),
                DeclaredBloodType = table.Column<int>(type: "integer", nullable: false),
                SubmittedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                DateVerified = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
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
            name: "AspNetUserClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                UserId = table.Column<string>(type: "text", nullable: false),
                ClaimType = table.Column<string>(type: "text", nullable: true),
                ClaimValue = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserLogins",
            columns: table => new
            {
                LoginProvider = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ProviderKey = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ProviderDisplayName = table.Column<string>(type: "text", nullable: true),
                UserId = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                table.ForeignKey(
                    name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserRoles",
            columns: table => new
            {
                UserId = table.Column<string>(type: "text", nullable: false),
                RoleId = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserTokens",
            columns: table => new
            {
                UserId = table.Column<string>(type: "text", nullable: false),
                LoginProvider = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Value = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                table.ForeignKey(
                    name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "DonorProfiles",
            columns: table => new
            {
                DonorProfileId = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                UserId = table.Column<string>(type: "text", nullable: false),
                BloodType = table.Column<int>(type: "integer", nullable: false),
                IsAvailable = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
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
            name: "BloodRequests",
            columns: table => new
            {
                BloodRequestId = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                RequesterId = table.Column<string>(type: "text", nullable: false),
                PatientInitials = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                BloodType = table.Column<int>(type: "integer", nullable: false),
                Hospital = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                BloodBankId = table.Column<int>(type: "integer", nullable: true),
                City = table.Column<int>(type: "integer", nullable: false),
                Latitude = table.Column<decimal>(type: "numeric(8,5)", precision: 8, scale: 5, nullable: false),
                Longitude = table.Column<decimal>(type: "numeric(8,5)", precision: 8, scale: 5, nullable: false),
                IsLocationApproximate = table.Column<bool>(type: "boolean", nullable: false),
                UnitsNeeded = table.Column<int>(type: "integer", nullable: false),
                Urgency = table.Column<int>(type: "integer", nullable: false),
                Deadline = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                RemovalReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                RemovedById = table.Column<string>(type: "text", nullable: true),
                RemovedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BloodRequests", x => x.BloodRequestId);
                table.CheckConstraint("CK_BloodRequest_Units", "\"UnitsNeeded\" BETWEEN 1 AND 10");
                table.ForeignKey(
                    name: "FK_BloodRequests_AspNetUsers_RemovedById",
                    column: x => x.RemovedById,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_BloodRequests_AspNetUsers_RequesterId",
                    column: x => x.RequesterId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_BloodRequests_BloodBanks_BloodBankId",
                    column: x => x.BloodBankId,
                    principalTable: "BloodBanks",
                    principalColumn: "BloodBankId",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "VerificationDocuments",
            columns: table => new
            {
                VerificationDocumentId = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                AccountVerificationId = table.Column<int>(type: "integer", nullable: false),
                DocumentType = table.Column<int>(type: "integer", nullable: false),
                StoredFileName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                OriginalFileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                ContentType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                UploadedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VerificationDocuments", x => x.VerificationDocumentId);
                table.ForeignKey(
                    name: "FK_VerificationDocuments_AccountVerifications_AccountVerificat~",
                    column: x => x.AccountVerificationId,
                    principalTable: "AccountVerifications",
                    principalColumn: "AccountVerificationId",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "DonationHistories",
            columns: table => new
            {
                DonationHistoryId = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                DonorProfileId = table.Column<int>(type: "integer", nullable: false),
                BloodRequestId = table.Column<int>(type: "integer", nullable: true),
                DonationDate = table.Column<DateOnly>(type: "date", nullable: false),
                DonationType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, defaultValue: "Whole Blood"),
                Hospital = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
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
                DonationResponseId = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                DonorProfileId = table.Column<int>(type: "integer", nullable: false),
                BloodRequestId = table.Column<int>(type: "integer", nullable: false),
                ResponseStatus = table.Column<int>(type: "integer", nullable: false),
                ResponseDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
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
            name: "IX_AspNetRoleClaims_RoleId",
            table: "AspNetRoleClaims",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "RoleNameIndex",
            table: "AspNetRoles",
            column: "NormalizedName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserClaims_UserId",
            table: "AspNetUserClaims",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserLogins_UserId",
            table: "AspNetUserLogins",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserRoles_RoleId",
            table: "AspNetUserRoles",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            table: "AspNetUsers",
            column: "NormalizedEmail");

        migrationBuilder.CreateIndex(
            name: "UserNameIndex",
            table: "AspNetUsers",
            column: "NormalizedUserName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BloodBanks_City",
            table: "BloodBanks",
            column: "City");

        migrationBuilder.CreateIndex(
            name: "IX_BloodDrives_EndsAt",
            table: "BloodDrives",
            column: "EndsAt");

        migrationBuilder.CreateIndex(
            name: "IX_BloodRequests_BloodBankId",
            table: "BloodRequests",
            column: "BloodBankId");

        migrationBuilder.CreateIndex(
            name: "IX_BloodRequests_RemovedById",
            table: "BloodRequests",
            column: "RemovedById");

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
            name: "IX_Stories_IsPublished_PublishedAt",
            table: "Stories",
            columns: new[] { "IsPublished", "PublishedAt" });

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
            name: "AspNetRoleClaims");

        migrationBuilder.DropTable(
            name: "AspNetUserClaims");

        migrationBuilder.DropTable(
            name: "AspNetUserLogins");

        migrationBuilder.DropTable(
            name: "AspNetUserRoles");

        migrationBuilder.DropTable(
            name: "AspNetUserTokens");

        migrationBuilder.DropTable(
            name: "BloodDrives");

        migrationBuilder.DropTable(
            name: "DonationHistories");

        migrationBuilder.DropTable(
            name: "DonationResponses");

        migrationBuilder.DropTable(
            name: "Stories");

        migrationBuilder.DropTable(
            name: "VerificationDocuments");

        migrationBuilder.DropTable(
            name: "AspNetRoles");

        migrationBuilder.DropTable(
            name: "BloodRequests");

        migrationBuilder.DropTable(
            name: "DonorProfiles");

        migrationBuilder.DropTable(
            name: "AccountVerifications");

        migrationBuilder.DropTable(
            name: "BloodBanks");

        migrationBuilder.DropTable(
            name: "AspNetUsers");
    }
}
