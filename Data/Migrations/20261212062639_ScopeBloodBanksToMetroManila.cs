using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dugtong.Data.Migrations;

/// <inheritdoc />
public partial class _20261212062639_ScopeBloodBanksToMetroManila : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<decimal>(
            name: "Longitude",
            table: "BloodBanks",
            type: "decimal(8,5)",
            precision: 8,
            scale: 5,
            nullable: true,
            oldClrType: typeof(decimal),
            oldType: "decimal(8,5)",
            oldPrecision: 8,
            oldScale: 5);

        migrationBuilder.AlterColumn<decimal>(
            name: "Latitude",
            table: "BloodBanks",
            type: "decimal(8,5)",
            precision: 8,
            scale: 5,
            nullable: true,
            oldClrType: typeof(decimal),
            oldType: "decimal(8,5)",
            oldPrecision: 8,
            oldScale: 5);

        // The supplied Metro Manila directory has addresses and hours, not coordinates or phone numbers.
        migrationBuilder.Sql("""
            DECLARE @ImportedAt datetime2 = '2026-12-12T06:26:39';

            -- Enrich the untouched starter listing for the same DOH facility, retaining its existing pin.
            UPDATE BloodBanks
            SET AddressLine = N'Philippine Blood Disease and Transfusion Center, 6512 Quezon Avenue, Diliman',
                Hours = N'Open 24 hours daily',
                UpdatedAt = @ImportedAt
            WHERE Name = N'Philippine Blood Center' AND City = N'Quezon City'
              AND CreatedAt = '2026-12-12T00:00:00' AND UpdatedAt = CreatedAt
              AND AddressLine IS NULL AND Hours IS NULL
              AND Latitude = 14.64730 AND Longitude = 121.04337;

            INSERT INTO BloodBanks (Name, AddressLine, City, Hours, CreatedAt, UpdatedAt)
            SELECT source.Name, source.AddressLine, source.City, source.Hours, @ImportedAt, @ImportedAt
            FROM (VALUES
                (N'Philippine Red Cross National Headquarters', N'37 EDSA corner Boni Avenue', N'Mandaluyong', N'Open 24 hours daily'),
                (N'Philippine Red Cross - Manila Port Area & PNRC Laboratory', N'Bonifacio Drive, Port Area', N'Manila', N'Monday to Friday, 8:00 AM – 5:00 PM'),
                (N'Philippine Red Cross Manila Chapter Building', N'Victoria Street, Intramuros', N'Manila', N'Open 24 hours daily'),
                (N'Philippine Red Cross Pasay City Chapter', N'2345 Aurora Boulevard (old Tramo)', N'Pasay', N'Extended daily hours (call ahead for weekend afternoon breaks)'),
                (N'Philippine Blood Center', N'Philippine Blood Disease and Transfusion Center, 6512 Quezon Avenue, Diliman', N'Quezon City', N'Open 24 hours daily'),
                (N'Philippine Blood Center (San Lazaro Compound)', N'Building 19, DOH San Lazaro Compound, Tayuman Road, Santa Cruz', N'Manila', N'Monday to Friday, 8:00 AM – 5:00 PM'),
                (N'PGH Blood Donor Center (Philippine General Hospital)', N'Taft Avenue, Ermita', N'Manila', N'Donor Center: 8:00 AM – 4:00 PM daily; Hospital Blood Bank: 24/7'),
                (N'National Kidney and Transplant Institute (NKTI)', N'East Avenue, Diliman', N'Quezon City', N'Open 24 hours daily'),
                (N'St. Luke’s Medical Center Quezon City', N'279 E. Rodriguez Sr. Avenue', N'Quezon City', N'Open 24 hours daily'),
                (N'Blood Bank Section - UERM Memorial Medical Center', N'Aurora Boulevard', N'Quezon City', N'Open 24 hours daily'),
                (N'Makati Medical Center', N'2 Amorsolo Street, Legazpi Village', N'Makati', N'Open 24 hours daily'),
                (N'The Medical City', N'Ortigas Avenue', N'Pasig', N'Open 24 hours daily')
            ) AS source (Name, AddressLine, City, Hours)
            WHERE NOT EXISTS (
                SELECT 1 FROM BloodBanks AS bank WHERE bank.Name = source.Name AND bank.City = source.City
            );
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DECLARE @ImportedAt datetime2 = '2026-12-12T06:26:39';

            DELETE FROM BloodBanks WHERE CreatedAt = @ImportedAt AND UpdatedAt = @ImportedAt;

            UPDATE BloodBanks
            SET AddressLine = NULL, Hours = NULL, UpdatedAt = CreatedAt
            WHERE Name = N'Philippine Blood Center' AND City = N'Quezon City'
              AND CreatedAt = '2026-12-12T00:00:00' AND UpdatedAt = @ImportedAt;

            IF EXISTS (SELECT 1 FROM BloodBanks WHERE Latitude IS NULL OR Longitude IS NULL)
                THROW 51000, 'Add pins to the remaining address-only blood banks before rolling back.', 1;
            """);

        migrationBuilder.AlterColumn<decimal>(
            name: "Longitude",
            table: "BloodBanks",
            type: "decimal(8,5)",
            precision: 8,
            scale: 5,
            nullable: false,
            oldClrType: typeof(decimal),
            oldType: "decimal(8,5)",
            oldPrecision: 8,
            oldScale: 5,
            oldNullable: true);

        migrationBuilder.AlterColumn<decimal>(
            name: "Latitude",
            table: "BloodBanks",
            type: "decimal(8,5)",
            precision: 8,
            scale: 5,
            nullable: false,
            oldClrType: typeof(decimal),
            oldType: "decimal(8,5)",
            oldPrecision: 8,
            oldScale: 5,
            oldNullable: true);
    }
}
