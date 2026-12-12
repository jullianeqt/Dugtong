using Dugtong.Models;
using Dugtong.ViewModels.Directory;

namespace Dugtong.Services;

/// <summary>Admin-posted blood drives across the Philippines, plus their .ics export. Role checks belong to the controller.</summary>
public interface IBloodDriveService
{
    /// <summary>Drives that have not ended yet, soonest first.</summary>
    Task<IReadOnlyList<BloodDrive>> ListUpcomingAsync();

    /// <summary>Every drive, latest start first (admin view).</summary>
    Task<IReadOnlyList<BloodDrive>> ListAllAsync();

    Task<BloodDrive?> FindAsync(int id);

    /// <summary>The drive must end in the future.</summary>
    Task<DirectoryResult> CreateAsync(BloodDriveFormViewModel vm);

    /// <summary>A past drive can still be corrected, so the end time may be in the past.</summary>
    Task<DirectoryResult> UpdateAsync(int id, BloodDriveFormViewModel vm);

    /// <summary>False when no drive has that id.</summary>
    Task<bool> DeleteAsync(int id);

    bool HasEnded(BloodDrive d);

    /// <summary>
    /// An RFC 5545 VCALENDAR with one VEVENT for the drive: CRLF line endings, lines folded at 75 octets,
    /// TEXT values escaped, times in UTC. <paramref name="detailsUrl"/> is the absolute URL of the drive's page.
    /// </summary>
    string BuildCalendar(BloodDrive d, string detailsUrl);
}
