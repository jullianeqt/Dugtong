using Dugtong.Models.Enums;

namespace Dugtong.Services;

/// <summary>One completed donation as the admin sees it. The donor's name is visible to admins only.</summary>
public sealed record AdminDonationRow(
    int DonationHistoryId, DateOnly DonationDate, string DonorName, BloodType DonorBloodType,
    string Hospital, BloodType? RequestBloodType, string DonationType);

public sealed record AdminDonationsReport(
    IReadOnlyList<AdminDonationRow> Rows, int TotalCount, int DistinctDonors, bool IsTruncated);

public enum DonationRangeError { None, FromAfterTo }

/// <summary>Read-side overview and CSV export of completed donations (DonationHistory). Role checks belong to the controller.</summary>
public interface IAdminDonationsService
{
    /// <summary>Validates the Manila calendar-date range. Null bounds are open-ended.</summary>
    DonationRangeError ValidateRange(DateOnly? from, DateOnly? to);

    /// <summary>Newest first. <paramref name="limit"/> caps the rows returned; totals always cover the whole range.</summary>
    Task<AdminDonationsReport> GetReportAsync(DateOnly? from, DateOnly? to, int limit = 500);

    /// <summary>All donations in the range as CSV text (header row included). Cells are escaped against CSV and formula injection.</summary>
    Task<string> ExportCsvAsync(DateOnly? from, DateOnly? to);
}
