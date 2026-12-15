using Dugtong.Models;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Data;

/// <summary>
/// Curated Metro Manila blood bank listings: the Development demo rows, their enrichment/removal, and the
/// opt-in starter directory for a new deployment (<c>Seed:StarterBloodBanks</c>).
/// </summary>
internal static class DemoBloodBankPins
{
    private static readonly DateTime ImportedAt = new(2026, 12, 12, 6, 26, 39, DateTimeKind.Utc);
    private static readonly DateTime StarterAt = new(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc);

    private sealed record Pin(string Name, string City, string Address, string Hours, decimal Latitude, decimal Longitude);

    // Coordinates were checked against the referenced facility sources and OpenStreetMap (ODbL;
    // © OpenStreetMap contributors). OSM way IDs are retained here to make the source traceable.
    private static readonly Pin[] Pins =
    [
        new("Philippine Red Cross National Headquarters", "Mandaluyong", "37 EDSA corner Boni Avenue", "Open 24 hours daily", 14.57215m, 121.04662m), // OSM way 60198081
        new("Philippine Red Cross - Manila Port Area & PNRC Laboratory", "Manila", "Bonifacio Drive, Port Area", "Monday to Friday, 8:00 AM – 5:00 PM", 14.58679m, 120.97286m), // coded destination 7Q62HXPF+P49; PRC locator https://redcross.org.ph/give-blood/
        new("Philippine Red Cross Manila Chapter Building", "Manila", "Victoria Street, Intramuros", "Open 24 hours daily", 14.58794m, 120.97616m), // OSM way 59342533
        new("Philippine Red Cross Pasay City Chapter", "Pasay", "2345 Aurora Boulevard (old Tramo)", "Extended daily hours (call ahead for weekend afternoon breaks)", 14.53086m, 121.00393m), // https://ph426019-philippine-national-red-cross-pasay-city-chapter.contact.page/map
        new("Philippine Blood Center (San Lazaro Compound)", "Manila", "Building 19, DOH San Lazaro Compound, Tayuman Road, Santa Cruz", "Monday to Friday, 8:00 AM – 5:00 PM", 14.61544m, 120.98194m), // Building 19; 7Q62JX8J+5Q https://www.google.com/maps/place?q=place_id:ChIJ11SzVPm1lzMRPzDDpnFALx4
        new("PGH Blood Donor Center (Philippine General Hospital)", "Manila", "Taft Avenue, Ermita", "Donor Center: 8:00 AM – 4:00 PM daily; Hospital Blood Bank: 24/7", 14.57777m, 120.98566m), // OSM way 90316401
        new("National Kidney and Transplant Institute (NKTI)", "Quezon City", "East Avenue, Diliman", "Open 24 hours daily", 14.64725m, 121.04725m), // OSM way 25795096
        new("St. Luke’s Medical Center Quezon City", "Quezon City", "279 E. Rodriguez Sr. Avenue", "Open 24 hours daily", 14.62288m, 121.02350m), // OSM way 836960349
        new("Blood Bank Section - UERM Memorial Medical Center", "Quezon City", "Aurora Boulevard", "Open 24 hours daily", 14.60667m, 121.02060m), // OSM way 35567304
        new("Makati Medical Center", "Makati", "2 Amorsolo Street, Legazpi Village", "Open 24 hours daily", 14.55928m, 121.01488m), // OSM way 49333995
        new("The Medical City", "Pasig", "Ortigas Avenue", "Open 24 hours daily", 14.58995m, 121.06931m), // OSM way 1435976373
    ];

    private sealed record Legacy(string Name, string City, string? Address, decimal Latitude, decimal Longitude);

    private static readonly Legacy[] LegacyStarters =
    [
        new("Philippine National Red Cross Muntinlupa Chapter", "Muntinlupa", "Prime Street", 14.42821m, 121.02668m),
        new("Red Cross Blood Bank", "Manila", "General Luna Street", 14.58798m, 120.97617m),
        new("Valenzuela City Blood Bank and Volunteer Center", "Valenzuela", null, 14.69335m, 120.96891m),
    ];

    // The original starter row the demo requests still use; it carries no address or hours.
    private static readonly Pin StarterBloodCenter =
        new("Philippine Blood Center", "Quezon City", "", "", 14.64730m, 121.04337m);

    /// <summary>
    /// Adds any of the named listings that are missing, so a fresh Development database can hold the demo
    /// requests. The schema migration inserts no blood banks (production starts with an empty directory).
    /// </summary>
    public static async Task EnsureListingsAsync(ApplicationDbContext db, IEnumerable<string> names, DateTime utcNow)
    {
        var wanted = names.ToHashSet();
        var existing = (await db.BloodBanks.Select(b => b.Name).ToListAsync()).ToHashSet();
        foreach (var pin in Pins.Append(StarterBloodCenter).Where(p => wanted.Contains(p.Name) && !existing.Contains(p.Name)))
        {
            db.BloodBanks.Add(new BloodBank
            {
                Name = pin.Name,
                City = pin.City,
                AddressLine = pin.Address.Length > 0 ? pin.Address : null,
                Hours = pin.Hours.Length > 0 ? pin.Hours : null,
                Latitude = pin.Latitude,
                Longitude = pin.Longitude,
                CreatedAt = utcNow,
                UpdatedAt = utcNow,
            });
        }
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Fills an <b>empty</b> directory with the curated listings, so a new deployment has blood banks to
    /// choose from. Does nothing once the directory holds any row, so an admin's edits and deletions stay.
    /// Returns the number of listings added.
    /// </summary>
    public static async Task<int> EnsureStarterDirectoryAsync(ApplicationDbContext db, DateTime utcNow)
    {
        if (await db.BloodBanks.AnyAsync())
            return 0;
        await EnsureListingsAsync(db, Pins.Select(p => p.Name), utcNow);
        return Pins.Length;
    }

    public static async Task ReconcileAsync(ApplicationDbContext db)
    {
        var banks = await db.BloodBanks.ToListAsync();
        foreach (var pin in Pins)
        {
            var row = banks.FirstOrDefault(b => b.Name == pin.Name && b.City == pin.City);
            if (row is null || row.CreatedAt != ImportedAt || row.UpdatedAt != ImportedAt ||
                row.AddressLine != pin.Address || row.Hours != pin.Hours || row.Phone is not null ||
                row.Latitude is not null || row.Longitude is not null)
                continue;

            row.Latitude = pin.Latitude;
            row.Longitude = pin.Longitude;
            row.UpdatedAt = ImportedAt;
        }

        foreach (var legacy in LegacyStarters)
        {
            var row = banks.FirstOrDefault(b => b.Name == legacy.Name && b.City == legacy.City);
            if (row is not null && row.CreatedAt == StarterAt && row.UpdatedAt == StarterAt &&
                row.AddressLine == legacy.Address && row.Phone is null && row.Hours is null &&
                row.Latitude == legacy.Latitude && row.Longitude == legacy.Longitude)
                db.BloodBanks.Remove(row);
        }

        await db.SaveChangesAsync();
    }
}
