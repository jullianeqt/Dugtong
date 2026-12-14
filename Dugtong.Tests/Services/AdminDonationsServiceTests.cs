using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Dugtong.Tests.Infrastructure;
using Microsoft.Data.Sqlite;

namespace Dugtong.Tests.Services;

public sealed class AdminDonationsServiceTests : IDisposable
{
    private readonly SqliteConnection _connection = TestDbFactory.OpenConnection();
    private readonly ApplicationDbContext _db;
    private readonly AdminDonationsService _sut;
    private static readonly DateTime Now = new(2026, 11, 25, 4, 0, 0);

    public AdminDonationsServiceTests()
    {
        _db = TestDbFactory.CreateContext(_connection);
        _sut = new AdminDonationsService(_db);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private int AddDonor(string id, string name, BloodType blood)
    {
        var u = new ApplicationUser
        {
            Id = id, UserName = id, Email = $"{id}@gmail.com", FullName = name, AddressLine = "Fake St",
            City = MetroManilaCity.Manila,
            DonorProfile = new DonorProfile { BloodType = blood, CreatedAt = Now, UpdatedAt = Now },
        };
        _db.Users.Add(u);
        _db.SaveChanges();
        return u.DonorProfile!.DonorProfileId;
    }

    private void AddDonation(int profileId, DateOnly date, string hospital = "Fake Hospital", int? requestId = null)
    {
        _db.DonationHistories.Add(new DonationHistory
        {
            DonorProfileId = profileId, DonationDate = date, Hospital = hospital, BloodRequestId = requestId, CreatedAt = Now,
        });
        _db.SaveChanges();
    }

    [Test]
    public async Task Report_FiltersByInclusiveDateRange_NewestFirst_WithTotals()
    {
        var a = AddDonor("a", "Ana Cruz", BloodType.OPositive);
        var b = AddDonor("b", "Ben Reyes", BloodType.ANegative);
        AddDonation(a, new DateOnly(2026, 1, 1));
        AddDonation(a, new DateOnly(2026, 2, 1));
        AddDonation(b, new DateOnly(2026, 3, 1));
        AddDonation(b, new DateOnly(2026, 4, 1));

        var report = await _sut.GetReportAsync(new DateOnly(2026, 2, 1), new DateOnly(2026, 3, 1));

        Assert.That(report.TotalCount, Is.EqualTo(2));
        Assert.That(report.DistinctDonors, Is.EqualTo(2));
        Assert.That(report.Rows.Select(r => r.DonationDate), Is.EqualTo([new DateOnly(2026, 3, 1), new DateOnly(2026, 2, 1)]));
        Assert.That(report.Rows[0].DonorName, Is.EqualTo("Ben Reyes"));
        Assert.That(report.Rows[0].DonorBloodType, Is.EqualTo(BloodType.ANegative));
    }

    [Test]
    public async Task Report_OpenEndedRange_ReturnsEverything_AndTruncatesRowsButNotTotals()
    {
        var a = AddDonor("a", "Ana Cruz", BloodType.OPositive);
        for (var i = 1; i <= 5; i++) AddDonation(a, new DateOnly(2026, i, 1));

        var report = await _sut.GetReportAsync(null, null, limit: 3);

        Assert.That(report.TotalCount, Is.EqualTo(5));
        Assert.That(report.Rows.Count, Is.EqualTo(3));
        Assert.That(report.IsTruncated, Is.True);
    }

    [Test]
    public async Task Report_FromAfterTo_IsInvalidAndEmpty()
    {
        var a = AddDonor("a", "Ana Cruz", BloodType.OPositive);
        AddDonation(a, new DateOnly(2026, 2, 1));
        var from = new DateOnly(2026, 3, 1);
        var to = new DateOnly(2026, 1, 1);

        Assert.That(_sut.ValidateRange(from, to), Is.EqualTo(DonationRangeError.FromAfterTo));
        Assert.That(_sut.ValidateRange(from, from), Is.EqualTo(DonationRangeError.None));
        Assert.That((await _sut.GetReportAsync(from, to)).Rows, Is.Empty);
    }

    [Test]
    public async Task Report_IncludesRequestBloodType_WhenLinkedToARequest()
    {
        var a = AddDonor("a", "Ana Cruz", BloodType.ONegative);
        var request = new BloodRequest
        {
            RequesterId = "a", PatientInitials = "XY", BloodType = BloodType.APositive, Hospital = "Fake Hospital",
            City = MetroManilaCity.Manila, UnitsNeeded = 1, Deadline = Now.AddDays(1), CreatedAt = Now,
        };
        _db.BloodRequests.Add(request);
        _db.SaveChanges();
        AddDonation(a, new DateOnly(2026, 5, 1), requestId: request.BloodRequestId);
        AddDonation(a, new DateOnly(2026, 4, 1));

        var rows = (await _sut.GetReportAsync(null, null)).Rows;

        Assert.That(rows[0].RequestBloodType, Is.EqualTo(BloodType.APositive));
        Assert.That(rows[1].RequestBloodType, Is.Null);
    }

    [Test]
    public async Task Export_HasHeaderAndEscapesCellsAndFormulas()
    {
        var a = AddDonor("a", "=HYPERLINK(\"x\")", BloodType.OPositive);
        AddDonation(a, new DateOnly(2026, 5, 1), hospital: "St. Luke's, Quezon City");

        var csv = await _sut.ExportCsvAsync(null, null);
        var lines = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.That(lines[0], Is.EqualTo("Date,Donor,Donor blood type,Hospital,Request blood type,Donation type"));
        Assert.That(lines[1], Is.EqualTo("2026-05-01,\"'=HYPERLINK(\"\"x\"\")\",O+,\"St. Luke's, Quezon City\",,Whole Blood"));
    }

    [TestCase("=1+1", "'=1+1")]
    [TestCase("+1", "'+1")]
    [TestCase("-1", "'-1")]
    [TestCase("@SUM(A1)", "'@SUM(A1)")]
    [TestCase("plain", "plain")]
    [TestCase("a,b", "\"a,b\"")]
    [TestCase("say \"hi\"", "\"say \"\"hi\"\"\"")]
    [TestCase("", "")]
    public void Cell_EscapesCsvAndGuardsFormulas(string input, string expected) =>
        Assert.That(AdminDonationsService.Cell(input), Is.EqualTo(expected));
}
