using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dugtong.Data.Migrations;

/// <inheritdoc />
public partial class _20261212130626_LinkBloodBanksToRequests : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "BloodBankId",
            table: "BloodRequests",
            type: "int",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_BloodRequests_BloodBankId",
            table: "BloodRequests",
            column: "BloodBankId");

        migrationBuilder.AddForeignKey(
            name: "FK_BloodRequests_BloodBanks_BloodBankId",
            table: "BloodRequests",
            column: "BloodBankId",
            principalTable: "BloodBanks",
            principalColumn: "BloodBankId",
            onDelete: ReferentialAction.SetNull);

        // Reconcile fake Development requests with the admin-managed directory. Exact-name rows are
        // linked for any account; older demo-only labels are replaced with their corresponding demo banks.
        migrationBuilder.Sql("""
            UPDATE r
            SET r.BloodBankId = b.BloodBankId,
                r.Hospital = b.Name,
                r.City = CASE b.City
                    WHEN N'Caloocan' THEN 0 WHEN N'Las Piñas' THEN 1 WHEN N'Makati' THEN 2
                    WHEN N'Malabon' THEN 3 WHEN N'Mandaluyong' THEN 4 WHEN N'Manila' THEN 5
                    WHEN N'Marikina' THEN 6 WHEN N'Muntinlupa' THEN 7 WHEN N'Navotas' THEN 8
                    WHEN N'Parañaque' THEN 9 WHEN N'Pasay' THEN 10 WHEN N'Pasig' THEN 11
                    WHEN N'Pateros' THEN 12 WHEN N'Quezon City' THEN 13 WHEN N'San Juan' THEN 14
                    WHEN N'Taguig' THEN 15 WHEN N'Valenzuela' THEN 16 ELSE r.City END,
                r.Latitude = COALESCE(b.Latitude, CASE b.City
                    WHEN N'Caloocan' THEN 14.65070 WHEN N'Las Piñas' THEN 14.44450 WHEN N'Makati' THEN 14.55470
                    WHEN N'Malabon' THEN 14.66810 WHEN N'Mandaluyong' THEN 14.57940 WHEN N'Manila' THEN 14.59950
                    WHEN N'Marikina' THEN 14.65070 WHEN N'Muntinlupa' THEN 14.40810 WHEN N'Navotas' THEN 14.66670
                    WHEN N'Parañaque' THEN 14.47930 WHEN N'Pasay' THEN 14.53780 WHEN N'Pasig' THEN 14.57640
                    WHEN N'Pateros' THEN 14.54560 WHEN N'Quezon City' THEN 14.67600 WHEN N'San Juan' THEN 14.60190
                    WHEN N'Taguig' THEN 14.51760 WHEN N'Valenzuela' THEN 14.70110 ELSE r.Latitude END),
                r.Longitude = COALESCE(b.Longitude, CASE b.City
                    WHEN N'Caloocan' THEN 120.96680 WHEN N'Las Piñas' THEN 120.99390 WHEN N'Makati' THEN 121.02440
                    WHEN N'Malabon' THEN 120.96580 WHEN N'Mandaluyong' THEN 121.03590 WHEN N'Manila' THEN 120.98420
                    WHEN N'Marikina' THEN 121.10290 WHEN N'Muntinlupa' THEN 121.04150 WHEN N'Navotas' THEN 120.94170
                    WHEN N'Parañaque' THEN 121.01980 WHEN N'Pasay' THEN 121.00140 WHEN N'Pasig' THEN 121.08510
                    WHEN N'Pateros' THEN 121.06870 WHEN N'Quezon City' THEN 121.04370 WHEN N'San Juan' THEN 121.03550
                    WHEN N'Taguig' THEN 121.05090 WHEN N'Valenzuela' THEN 120.98300 ELSE r.Longitude END),
                r.IsLocationApproximate = CASE WHEN b.Latitude IS NULL OR b.Longitude IS NULL THEN 1 ELSE 0 END
            FROM dbo.BloodRequests AS r
            JOIN dbo.AspNetUsers AS u ON u.Id = r.RequesterId
            CROSS APPLY (SELECT CASE
                WHEN r.Hospital = N'Demo General Hospital' THEN N'Philippine Red Cross Manila Chapter Building'
                WHEN r.Hospital = N'Demo Medical Center' THEN N'Philippine Blood Center'
                WHEN r.Hospital = N'Demo City Hospital' THEN N'Makati Medical Center'
                WHEN r.Hospital = N'Demo Community Hospital' THEN N'The Medical City'
                WHEN r.Hospital = N'Demo Heart Institute' THEN N'Makati Medical Center'
                WHEN r.Hospital = N'Demo Children''s Hospital' THEN N'St. Luke’s Medical Center Quezon City'
                WHEN r.Hospital = N'Demo District Hospital' THEN N'Philippine Blood Center (San Lazaro Compound)'
                WHEN u.Email LIKE N'%.test' AND r.City = 0 THEN N'Philippine Blood Center (San Lazaro Compound)'
                WHEN u.Email LIKE N'%.test' AND r.City = 1 THEN N'Makati Medical Center'
                WHEN u.Email LIKE N'%.test' AND r.City = 2 THEN N'Makati Medical Center'
                WHEN u.Email LIKE N'%.test' AND r.City = 3 THEN N'Philippine Blood Center (San Lazaro Compound)'
                WHEN u.Email LIKE N'%.test' AND r.City = 4 THEN N'Philippine Red Cross National Headquarters'
                WHEN u.Email LIKE N'%.test' AND r.City = 5 THEN N'Philippine Red Cross Manila Chapter Building'
                WHEN u.Email LIKE N'%.test' AND r.City = 6 THEN N'National Kidney and Transplant Institute (NKTI)'
                WHEN u.Email LIKE N'%.test' AND r.City = 7 THEN N'Makati Medical Center'
                WHEN u.Email LIKE N'%.test' AND r.City = 8 THEN N'Philippine Blood Center (San Lazaro Compound)'
                WHEN u.Email LIKE N'%.test' AND r.City = 9 THEN N'Philippine Red Cross Pasay City Chapter'
                WHEN u.Email LIKE N'%.test' AND r.City = 10 THEN N'Philippine Red Cross Pasay City Chapter'
                WHEN u.Email LIKE N'%.test' AND r.City = 11 THEN N'The Medical City'
                WHEN u.Email LIKE N'%.test' AND r.City = 12 THEN N'The Medical City'
                WHEN u.Email LIKE N'%.test' AND r.City = 13 THEN N'Philippine Blood Center'
                WHEN u.Email LIKE N'%.test' AND r.City = 14 THEN N'Philippine Red Cross National Headquarters'
                WHEN u.Email LIKE N'%.test' AND r.City = 15 THEN N'Makati Medical Center'
                WHEN u.Email LIKE N'%.test' AND r.City = 16 THEN N'National Kidney and Transplant Institute (NKTI)'
                ELSE r.Hospital END) AS target(BankName)
            JOIN dbo.BloodBanks AS b ON b.Name = target.BankName
            WHERE r.BloodBankId IS NULL
              AND (u.Email LIKE N'%.test' OR
                   (r.Hospital = b.Name AND r.City = CASE b.City
                    WHEN N'Caloocan' THEN 0 WHEN N'Las Piñas' THEN 1 WHEN N'Makati' THEN 2
                    WHEN N'Malabon' THEN 3 WHEN N'Mandaluyong' THEN 4 WHEN N'Manila' THEN 5
                    WHEN N'Marikina' THEN 6 WHEN N'Muntinlupa' THEN 7 WHEN N'Navotas' THEN 8
                    WHEN N'Parañaque' THEN 9 WHEN N'Pasay' THEN 10 WHEN N'Pasig' THEN 11
                    WHEN N'Pateros' THEN 12 WHEN N'Quezon City' THEN 13 WHEN N'San Juan' THEN 14
                    WHEN N'Taguig' THEN 15 WHEN N'Valenzuela' THEN 16 ELSE -1 END));
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_BloodRequests_BloodBanks_BloodBankId",
            table: "BloodRequests");

        migrationBuilder.DropIndex(
            name: "IX_BloodRequests_BloodBankId",
            table: "BloodRequests");

        migrationBuilder.DropColumn(
            name: "BloodBankId",
            table: "BloodRequests");
    }
}
