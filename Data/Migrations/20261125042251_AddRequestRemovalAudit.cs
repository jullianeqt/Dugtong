using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dugtong.Data.Migrations;

/// <inheritdoc />
public partial class AddRequestRemovalAudit : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "RemovalReason",
            table: "BloodRequests",
            type: "nvarchar(500)",
            maxLength: 500,
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "RemovedAt",
            table: "BloodRequests",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RemovedById",
            table: "BloodRequests",
            type: "nvarchar(450)",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_BloodRequests_RemovedById",
            table: "BloodRequests",
            column: "RemovedById");

        migrationBuilder.AddForeignKey(
            name: "FK_BloodRequests_AspNetUsers_RemovedById",
            table: "BloodRequests",
            column: "RemovedById",
            principalTable: "AspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_BloodRequests_AspNetUsers_RemovedById",
            table: "BloodRequests");

        migrationBuilder.DropIndex(
            name: "IX_BloodRequests_RemovedById",
            table: "BloodRequests");

        migrationBuilder.DropColumn(
            name: "RemovalReason",
            table: "BloodRequests");

        migrationBuilder.DropColumn(
            name: "RemovedAt",
            table: "BloodRequests");

        migrationBuilder.DropColumn(
            name: "RemovedById",
            table: "BloodRequests");
    }
}
