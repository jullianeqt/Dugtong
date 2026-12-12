using System.Globalization;
using System.Text;
using Dugtong.Data;
using Dugtong.Helpers;
using Dugtong.Models;
using Dugtong.ViewModels.Directory;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class BloodDriveService(ApplicationDbContext db, TimeProvider timeProvider) : IBloodDriveService
{
    /// <summary>RFC 5545 §3.1: lines longer than 75 octets (excluding the CRLF) are folded.</summary>
    private const int MaxLineOctets = 75;

    private const string UtcFormat = "yyyyMMdd'T'HHmmss'Z'";

    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    public async Task<IReadOnlyList<BloodDrive>> ListUpcomingAsync()
    {
        var now = Now;
        return await db.BloodDrives.AsNoTracking()
            .Where(d => d.EndsAt > now)
            .OrderBy(d => d.StartsAt).ThenBy(d => d.BloodDriveId)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<BloodDrive>> ListAllAsync() =>
        await db.BloodDrives.AsNoTracking()
            .OrderByDescending(d => d.StartsAt).ThenByDescending(d => d.BloodDriveId)
            .ToListAsync();

    public Task<BloodDrive?> FindAsync(int id) =>
        db.BloodDrives.AsNoTracking().FirstOrDefaultAsync(d => d.BloodDriveId == id);

    public async Task<DirectoryResult> CreateAsync(BloodDriveFormViewModel vm)
    {
        var drive = new BloodDrive { CreatedAt = Now };
        var errors = Apply(drive, vm, requireFutureEnd: true);
        if (errors.Count > 0)
            return DirectoryResult.Invalid(errors);

        drive.UpdatedAt = drive.CreatedAt;
        db.BloodDrives.Add(drive);
        await db.SaveChangesAsync();
        return DirectoryResult.Ok(drive.BloodDriveId);
    }

    public async Task<DirectoryResult> UpdateAsync(int id, BloodDriveFormViewModel vm)
    {
        var drive = await db.BloodDrives.FirstOrDefaultAsync(d => d.BloodDriveId == id);
        if (drive is null)
            return DirectoryResult.NotFound();

        var errors = Apply(drive, vm, requireFutureEnd: false);
        if (errors.Count > 0)
            return DirectoryResult.Invalid(errors);

        drive.UpdatedAt = Now;
        await db.SaveChangesAsync();
        return DirectoryResult.Ok(id);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var drive = await db.BloodDrives.FirstOrDefaultAsync(d => d.BloodDriveId == id);
        if (drive is null)
            return false;

        db.BloodDrives.Remove(drive);
        await db.SaveChangesAsync();
        return true;
    }

    public bool HasEnded(BloodDrive d) => d.EndsAt <= Now;

    public string BuildCalendar(BloodDrive d, string detailsUrl)
    {
        var description = string.IsNullOrWhiteSpace(d.Details) ? detailsUrl : $"{d.Details.Trim()}\n\n{detailsUrl}";

        var sb = new StringBuilder();
        AppendLine(sb, "BEGIN:VCALENDAR");
        AppendLine(sb, "VERSION:2.0");
        AppendLine(sb, "PRODID:-//DUG+ONG//Blood drives//EN");
        AppendLine(sb, "CALSCALE:GREGORIAN");
        AppendLine(sb, "METHOD:PUBLISH");
        AppendLine(sb, "BEGIN:VEVENT");
        AppendLine(sb, $"UID:blood-drive-{d.BloodDriveId.ToString(CultureInfo.InvariantCulture)}@dugtong");
        AppendLine(sb, "DTSTAMP:" + FormatUtc(Now));
        AppendLine(sb, "DTSTART:" + FormatUtc(d.StartsAt));
        AppendLine(sb, "DTEND:" + FormatUtc(d.EndsAt));
        AppendLine(sb, "SUMMARY:" + EscapeText(d.Title));
        AppendLine(sb, "LOCATION:" + EscapeText($"{d.Venue}, {d.City}"));
        AppendLine(sb, "DESCRIPTION:" + EscapeText(description));
        AppendLine(sb, "URL:" + StripControls(detailsUrl));
        AppendLine(sb, "GEO:" + d.Latitude.ToString(CultureInfo.InvariantCulture) + ";" + d.Longitude.ToString(CultureInfo.InvariantCulture));
        AppendLine(sb, "END:VEVENT");
        AppendLine(sb, "END:VCALENDAR");
        return sb.ToString();
    }

    /// <summary>Validates and copies the form onto the entity. The entity is only changed when there are no errors.</summary>
    private List<(string, string)> Apply(BloodDrive drive, BloodDriveFormViewModel vm, bool requireFutureEnd)
    {
        var errors = new List<(string, string)>();
        var title = DirectoryInput.Required(vm.Title, nameof(vm.Title), "Title", errors);
        var venue = DirectoryInput.Required(vm.Venue, nameof(vm.Venue), "Venue", errors);
        var city = DirectoryInput.Required(vm.City, nameof(vm.City), "City", errors);
        var location = DirectoryInput.Location(vm.Latitude, vm.Longitude, nameof(vm.Latitude), errors);

        DateTime? startsAt = vm.StartsAt is { } s ? ManilaTime.ToUtc(s) : null;   // entered as Manila time, stored as UTC
        DateTime? endsAt = vm.EndsAt is { } e ? ManilaTime.ToUtc(e) : null;
        if (startsAt is null)
            errors.Add((nameof(vm.StartsAt), "Enter when the drive starts."));
        if (endsAt is null)
            errors.Add((nameof(vm.EndsAt), "Enter when the drive ends."));
        if (startsAt is not null && endsAt is not null && endsAt <= startsAt)
            errors.Add((nameof(vm.EndsAt), "The end time must be after the start time."));
        else if (requireFutureEnd && endsAt is not null && endsAt <= Now)
            errors.Add((nameof(vm.EndsAt), "The drive must end in the future."));

        if (errors.Count > 0)
            return errors;

        drive.Title = title;
        drive.Organizer = DirectoryInput.Optional(vm.Organizer);
        drive.Venue = venue;
        drive.City = city;
        (drive.Latitude, drive.Longitude) = location!.Value;
        drive.StartsAt = startsAt!.Value;
        drive.EndsAt = endsAt!.Value;
        drive.Details = DirectoryInput.Optional(vm.Details);
        return errors;
    }

    private static string FormatUtc(DateTime utc) => utc.ToString(UtcFormat, CultureInfo.InvariantCulture);

    /// <summary>RFC 5545 §3.3.11 TEXT: escape backslash, semicolon and comma; newlines become \n; other controls are dropped.</summary>
    private static string EscapeText(string value)
    {
        var sb = new StringBuilder(value.Length + 8);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            switch (c)
            {
                case '\\': sb.Append(@"\\"); break;
                case ';': sb.Append(@"\;"); break;
                case ',': sb.Append(@"\,"); break;
                case '\r':
                    if (i + 1 < value.Length && value[i + 1] == '\n')
                        i++;
                    sb.Append(@"\n");
                    break;
                case '\n': sb.Append(@"\n"); break;
                case '\t': sb.Append(c); break;
                default:
                    if (!char.IsControl(c))
                        sb.Append(c);
                    break;
            }
        }
        return sb.ToString();
    }

    /// <summary>A URI value is not TEXT-escaped, but must not carry line breaks or other controls.</summary>
    private static string StripControls(string value) =>
        string.Concat(value.Where(c => !char.IsControl(c)));

    /// <summary>
    /// Appends one content line, folded so no physical line exceeds 75 octets of UTF-8 (a continuation line's
    /// leading space counts), without splitting a character. Every line ends with CRLF.
    /// </summary>
    private static void AppendLine(StringBuilder sb, string line)
    {
        var octets = 0;
        for (var i = 0; i < line.Length;)
        {
            var length = char.IsSurrogatePair(line, i) ? 2 : 1;
            var size = Encoding.UTF8.GetByteCount(line.AsSpan(i, length));
            if (octets + size > MaxLineOctets)
            {
                sb.Append("\r\n ");
                octets = 1;
            }
            sb.Append(line, i, length);
            octets += size;
            i += length;
        }
        sb.Append("\r\n");
    }
}
