using System.Globalization;
using System.Text;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class AdminDonationsService(ApplicationDbContext db) : IAdminDonationsService
{
    public DonationRangeError ValidateRange(DateOnly? from, DateOnly? to) =>
        from is { } f && to is { } t && f > t ? DonationRangeError.FromAfterTo : DonationRangeError.None;

    private IQueryable<DonationHistory> InRange(DateOnly? from, DateOnly? to)
    {
        var q = db.DonationHistories.AsNoTracking();
        if (from is { } f) q = q.Where(h => h.DonationDate >= f);
        if (to is { } t) q = q.Where(h => h.DonationDate <= t);
        return q;
    }

    private static IQueryable<AdminDonationRow> Project(IQueryable<DonationHistory> q) =>
        q.OrderByDescending(h => h.DonationDate).ThenByDescending(h => h.DonationHistoryId)
         .Select(h => new AdminDonationRow(
             h.DonationHistoryId, h.DonationDate, h.DonorProfile.User.FullName, h.DonorProfile.BloodType,
             h.Hospital, h.BloodRequest != null ? h.BloodRequest.BloodType : (BloodType?)null, h.DonationType));

    public async Task<AdminDonationsReport> GetReportAsync(DateOnly? from, DateOnly? to, int limit = 500)
    {
        if (ValidateRange(from, to) != DonationRangeError.None)
            return new AdminDonationsReport([], 0, 0, false);

        var q = InRange(from, to);
        var total = await q.CountAsync();
        var donors = await q.Select(h => h.DonorProfileId).Distinct().CountAsync();
        var rows = await Project(q).Take(limit).ToListAsync();
        return new AdminDonationsReport(rows, total, donors, total > rows.Count);
    }

    public async Task<string> ExportCsvAsync(DateOnly? from, DateOnly? to)
    {
        var sb = new StringBuilder();
        sb.Append("Date,Donor,Donor blood type,Hospital,Request blood type,Donation type\r\n");
        if (ValidateRange(from, to) != DonationRangeError.None) return sb.ToString();

        foreach (var r in await Project(InRange(from, to)).ToListAsync())
        {
            sb.Append(string.Join(',',
                Cell(r.DonationDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                Cell(r.DonorName), Cell(r.DonorBloodType.GetDisplayName()), Cell(r.Hospital),
                Cell(r.RequestBloodType?.GetDisplayName() ?? ""), Cell(r.DonationType))).Append("\r\n");
        }
        return sb.ToString();
    }

    /// <summary>RFC 4180 quoting plus a guard: cells a spreadsheet would read as a formula get a leading apostrophe.</summary>
    public static string Cell(string value)
    {
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
            value = "'" + value;
        return value.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }
}
