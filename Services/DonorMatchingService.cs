using System.Globalization;
using System.Linq.Expressions;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class DonorMatchingService(
    ApplicationDbContext db,
    IBloodCompatibilityService compatibility,
    IDonationCooldownService cooldown,
    IDistanceService distance,
    IAccountVerificationService verification,
    TimeProvider timeProvider) : IDonorMatchingService
{
    public async Task<IReadOnlyList<MatchResultViewModel>> GetCompatibleRequestsForDonorAsync(string donorUserId, double? maxKm = null)
    {
        var donor = await EligibleDonors()
            .Where(p => p.UserId == donorUserId)
            .Select(p => new { p.DonorProfileId, p.BloodType, p.User })
            .FirstOrDefaultAsync();
        if (donor is null)
        {
            return [];
        }

        var canGiveTo = compatibility.CanDonateTo(donor.BloodType).ToList();
        var donorId = donor.DonorProfileId;

        var requests = await OpenRequests()
            .Where(r => canGiveTo.Contains(r.BloodType) && r.RequesterId != donorUserId)
            .Select(r => new
            {
                r.BloodRequestId, r.BloodType, r.Hospital, r.City, r.Latitude, r.Longitude, r.IsLocationApproximate,
                r.Urgency, r.Deadline, r.UnitsNeeded,
                MyResponse = db.DonationResponses
                    .Where(x => x.BloodRequestId == r.BloodRequestId && x.DonorProfileId == donorId)
                    .Select(x => (ResponseStatus?)x.ResponseStatus)
                    .FirstOrDefault(),
                MyResponseId = db.DonationResponses
                    .Where(x => x.BloodRequestId == r.BloodRequestId && x.DonorProfileId == donorId)
                    .Select(x => (int?)x.DonationResponseId)
                    .FirstOrDefault(),
            })
            .ToListAsync();

        var donorPoint = distance.ResolveUserLocation(donor.User);
        var donorType = donor.BloodType.GetDisplayName();

        var results = new List<MatchResultViewModel>();
        foreach (var r in requests)
        {
            var hospital = new GeoPoint((double)r.Latitude, (double)r.Longitude, r.IsLocationApproximate);
            var km = distance.Kilometers(donorPoint, hospital);
            if (maxKm is not null && km > maxKm.Value)
            {
                continue;
            }

            var approx = donorPoint.IsApproximate || hospital.IsApproximate;
            var exact = r.BloodType == donor.BloodType;
            var requestType = r.BloodType.GetDisplayName();
            var reason = exact
                ? $"Your {donorType} blood matches this {requestType} request"
                : $"Your {donorType} blood is compatible with this {requestType} request";

            results.Add(new MatchResultViewModel
            {
                BloodRequestId = r.BloodRequestId,
                RequestBloodType = requestType,
                Hospital = r.Hospital,
                City = r.City.GetDisplayName(),
                HospitalLatitude = r.Latitude,
                HospitalLongitude = r.Longitude,
                Urgency = r.Urgency,
                Deadline = r.Deadline,
                UnitsNeeded = r.UnitsNeeded,
                MyResponse = r.MyResponse,
                MyResponseId = r.MyResponseId,
                DonorBloodType = donorType,
                DistanceKm = km,
                IsDistanceApproximate = approx,
                IsExactMatch = exact,
                Explanation = $"{reason} · {distance.Format(km, approx)}.",
            });
        }

        return Sort(results);
    }

    public async Task<IReadOnlyList<MatchResultViewModel>> GetCompatibleDonorsForRequestAsync(
        int bloodRequestId, string requesterUserId, bool isAdmin)
    {
        var request = await db.BloodRequests.AsNoTracking()
            .Where(r => r.BloodRequestId == bloodRequestId)
            .Select(r => new
            {
                r.BloodRequestId, r.RequesterId, r.BloodType, r.Latitude, r.Longitude,
                r.IsLocationApproximate, r.Urgency, r.Deadline,
            })
            .FirstOrDefaultAsync()
            ?? throw new KeyNotFoundException($"Blood request {bloodRequestId} was not found.");

        if (!isAdmin && request.RequesterId != requesterUserId)
        {
            throw new UnauthorizedAccessException("Only the requester or an admin can see matching donors.");
        }

        var isOpen = await OpenRequests().AnyAsync(r => r.BloodRequestId == bloodRequestId);
        if (!isOpen)
        {
            return [];
        }

        var canReceiveFrom = compatibility.CanReceiveFrom(request.BloodType).ToList();
        var ownerId = request.RequesterId;

        var donors = await EligibleDonors()
            .Where(p => canReceiveFrom.Contains(p.BloodType) && p.UserId != ownerId)
            // Donors who declined, accepted or completed THIS request are not "available" for it:
            // decliners said no; accepted/completed ones are listed in the Accepted donors section.
            .Where(p => !db.DonationResponses.Any(r => r.BloodRequestId == bloodRequestId
                && r.DonorProfileId == p.DonorProfileId
                && (r.ResponseStatus == ResponseStatus.Declined
                    || r.ResponseStatus == ResponseStatus.Accepted
                    || r.ResponseStatus == ResponseStatus.Completed)))
            .Select(p => new { p.DonorProfileId, p.BloodType, p.User })
            .ToListAsync();

        var hospital = new GeoPoint((double)request.Latitude, (double)request.Longitude, request.IsLocationApproximate);
        var requestType = request.BloodType.GetDisplayName();

        var results = new List<MatchResultViewModel>();
        foreach (var d in donors)
        {
            var donorPoint = distance.ResolveUserLocation(d.User);
            var rounded = distance.RoundToHalfKm(distance.Kilometers(donorPoint, hospital));
            var approx = donorPoint.IsApproximate || hospital.IsApproximate;
            var exact = d.BloodType == request.BloodType;
            var donorType = d.BloodType.GetDisplayName();
            var city = d.User.City.GetDisplayName();
            var how = exact ? "matches" : "can give to";
            var away = rounded < 0.5
                ? "< 0.5 km"
                : $"≈ {rounded.ToString("0.0", CultureInfo.InvariantCulture)} km{(approx ? " (approx.)" : "")}";

            // Only privacy-safe fields are copied: no phone, e-mail or coordinates.
            results.Add(new MatchResultViewModel
            {
                BloodRequestId = request.BloodRequestId,
                RequestBloodType = requestType,
                Urgency = request.Urgency,
                Deadline = request.Deadline,
                DonorProfileId = d.DonorProfileId,
                DonorDisplayName = ShortName(d.User.FullName),
                DonorBloodType = donorType,
                DonorCity = city,
                DistanceKm = rounded,
                IsDistanceApproximate = approx,
                IsExactMatch = exact,
                Explanation = $"{donorType} donor {how} your {requestType} patient · {away} · {city}",
            });
        }

        return Sort(results);
    }

    /// <summary>Verified, available donors who are not in cooldown. Translates to SQL.</summary>
    private IQueryable<DonorProfile> EligibleDonors()
    {
        var today = Helpers.ManilaTime.DateOf(timeProvider.GetUtcNow().UtcDateTime);   // cooldown uses the Manila calendar date
        var verifiedIds = ActiveVerifiedUserIds();
        return db.DonorProfiles.AsNoTracking()
            .Where(p => p.IsAvailable)
            .Where(cooldown.NotInCooldown(today))
            .Where(p => verifiedIds.Contains(p.UserId));
    }

    /// <summary>Open/Matched, not past deadline, requester verified. Translates to SQL.</summary>
    private IQueryable<BloodRequest> OpenRequests()
    {
        var verifiedIds = ActiveVerifiedUserIds();
        return db.BloodRequests.AsNoTracking()
            .Where(IsOpenAt(timeProvider.GetUtcNow().UtcDateTime))
            .Where(r => verifiedIds.Contains(r.RequesterId));
    }

    /// <summary>Verified users that an admin has not locked (a lock sets LockoutEnd to MaxValue).</summary>
    private IQueryable<string> ActiveVerifiedUserIds() =>
        verification.WhereVerified(db.Users.AsNoTracking())
            .Where(u => u.LockoutEnd != DateTimeOffset.MaxValue)
            .Select(u => u.Id);

    // Single home of the open-request rule so #33's shared expiry filter can replace it.
    // Deadlines are stored in UTC, so compare against UTC now, the same clock BloodRequestService.IsOpen uses. Does not write the Expired status.
    private static Expression<Func<BloodRequest, bool>> IsOpenAt(DateTime utcNow) =>
        r => (r.Status == RequestStatus.Open || r.Status == RequestStatus.Matched) && r.Deadline > utcNow;

    /// <summary>Distance, exact type first, urgency (Critical first), nearest deadline.</summary>
    private static List<MatchResultViewModel> Sort(List<MatchResultViewModel> list) =>
        list.OrderBy(m => m.DistanceKm)
            .ThenByDescending(m => m.IsExactMatch)
            .ThenByDescending(m => m.Urgency)
            .ThenBy(m => m.Deadline)
            .ToList();

    /// <summary>"Paolo Reyes" becomes "Paolo R."; a single name is returned as is.</summary>
    public static string ShortName(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch
        {
            0 => "Donor",
            1 => parts[0],
            _ => $"{parts[0]} {char.ToUpperInvariant(parts[^1][0])}.",
        };
    }
}
