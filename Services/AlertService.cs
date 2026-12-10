using Dugtong.Data;
using Dugtong.Helpers;
using Dugtong.Models.Enums;
using Dugtong.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class AlertService(
    ApplicationDbContext db,
    IAccountVerificationService verifications,
    IDonorProfileService profiles,
    IDonationCooldownService cooldown,
    IDonorRequestsService donorRequests,
    TimeProvider timeProvider) : IAlertService
{
    private const int MaxItems = 60;

    public async Task<AlertsViewModel> GetAsync(string userId, AlertCategory? filter)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var all = new List<AlertItemViewModel>();
        all.AddRange(await AccountAlertsAsync(userId));
        all.AddRange(await RequesterAlertsAsync(userId, now));
        all.AddRange(await DonorAlertsAsync(userId, now));

        var ordered = all.OrderByDescending(a => a.OccurredAtUtc).Take(MaxItems).ToList();
        return new AlertsViewModel
        {
            Filter = filter,
            Items = filter is { } f ? ordered.Where(a => a.Category == f).ToList() : ordered,
            Counts = ordered.GroupBy(a => a.Category).ToDictionary(g => g.Key, g => g.Count()),
            TotalCount = ordered.Count,
            NowUtc = now,
        };
    }

    public async Task<int> CountNeedsAttentionAsync(string userId)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var count = 0;

        var latest = await verifications.GetLatestAsync(userId);
        if (latest?.Status == VerificationStatus.Rejected) count++;

        // Accepted donors on the user's active requests, awaiting "mark completed".
        count += await db.DonationResponses.AsNoTracking().CountAsync(d =>
            d.ResponseStatus == ResponseStatus.Accepted
            && d.BloodRequest.RequesterId == userId
            && (d.BloodRequest.Status == RequestStatus.Open || d.BloodRequest.Status == RequestStatus.Matched)
            && d.BloodRequest.Deadline > now);

        // Requests whose units are all donated but not yet marked fulfilled.
        count += (await MatchedWithDonationsAsync(userId, now)).Count(r => r.Units >= r.UnitsNeeded);

        if (latest?.Status == VerificationStatus.Approved && await NewCompatibleRequestCountAsync(userId) > 0) count++;
        return count;
    }

    // ---- Account ----

    private async Task<IEnumerable<AlertItemViewModel>> AccountAlertsAsync(string userId)
    {
        var latest = await verifications.GetLatestAsync(userId);
        if (latest is null) return [];

        var item = latest.Status switch
        {
            VerificationStatus.Approved => new AlertItemViewModel
            {
                Category = AlertCategory.Account, Tone = AlertTone.Ok, Icon = "shield-check",
                Title = "Your account is verified",
                Detail = "You can post requests and respond to compatible requests.",
                OccurredAtUtc = latest.DateVerified ?? latest.SubmittedAt,
                LinkController = "Verification", LinkLabel = "View status",
            },
            VerificationStatus.Rejected => new AlertItemViewModel
            {
                Category = AlertCategory.Account, Tone = AlertTone.Crimson, Icon = "triangle-alert",
                Title = "Verification needs changes",
                Detail = string.IsNullOrWhiteSpace(latest.Remarks) ? "An admin could not approve your documents." : $"Admin remarks: {latest.Remarks}",
                OccurredAtUtc = latest.DateVerified ?? latest.SubmittedAt,
                NeedsAttention = true,
                LinkController = "Verification", LinkLabel = "Fix and resubmit",
            },
            _ => new AlertItemViewModel
            {
                Category = AlertCategory.Account, Tone = AlertTone.Amber, Icon = "hourglass",
                Title = "Verification is under review",
                Detail = "An admin is checking your documents. You can donate or request once approved.",
                OccurredAtUtc = latest.SubmittedAt,
                LinkController = "Verification", LinkLabel = "View status",
            },
        };
        return [item];
    }

    // ---- Requester ----

    private async Task<IEnumerable<AlertItemViewModel>> RequesterAlertsAsync(string userId, DateTime now)
    {
        var items = new List<AlertItemViewModel>();

        var accepted = await db.DonationResponses.AsNoTracking()
            .Where(d => d.ResponseStatus == ResponseStatus.Accepted && d.BloodRequest.RequesterId == userId)
            .Select(d => new
            {
                d.BloodRequestId, d.ResponseDate, d.BloodRequest.Hospital, d.BloodRequest.Status, d.BloodRequest.Deadline,
            })
            .OrderByDescending(d => d.ResponseDate).Take(20).ToListAsync();
        foreach (var a in accepted)
        {
            var active = a.Status is RequestStatus.Open or RequestStatus.Matched && a.Deadline > now;
            items.Add(new AlertItemViewModel
            {
                Category = AlertCategory.Requester, Tone = AlertTone.Teal, Icon = "heart",
                Title = "A donor accepted your request",
                Detail = active ? $"{a.Hospital}. Mark the donation completed once it happens at the hospital." : a.Hospital,
                OccurredAtUtc = a.ResponseDate, NeedsAttention = active,
                LinkController = "BloodRequest", LinkAction = "Details", LinkId = a.BloodRequestId, LinkLabel = "View request",
            });
        }

        var received = await db.DonationHistories.AsNoTracking()
            .Where(h => h.BloodRequest != null && h.BloodRequest.RequesterId == userId)
            .OrderByDescending(h => h.CreatedAt).Take(20)
            .Select(h => new { h.BloodRequestId, h.CreatedAt, h.Hospital })
            .ToListAsync();
        items.AddRange(received.Select(h => new AlertItemViewModel
        {
            Category = AlertCategory.Requester, Tone = AlertTone.Ok, Icon = "droplet",
            Title = "A donation was completed",
            Detail = string.IsNullOrWhiteSpace(h.Hospital) ? "Donation recorded for your request." : $"{h.Hospital}. Donation recorded for your request.",
            OccurredAtUtc = h.CreatedAt,
            LinkController = "BloodRequest", LinkAction = "Details", LinkId = h.BloodRequestId, LinkLabel = "View request",
        }));

        var ended = await db.BloodRequests.AsNoTracking()
            .Where(r => r.RequesterId == userId
                && (r.Status == RequestStatus.Expired
                    || r.Status == RequestStatus.Open && r.Deadline <= now
                    || r.Status == RequestStatus.Matched && r.Deadline <= now
                    || r.Status == RequestStatus.Removed && r.RemovalReason != null))
            .Select(r => new
            {
                r.BloodRequestId, r.Hospital, r.Status, r.Deadline, r.RemovalReason, r.RemovedAt, r.UnitsNeeded,
                Units = r.DonationHistories.Count,
            })
            .OrderByDescending(r => r.Deadline).Take(20).ToListAsync();
        foreach (var r in ended)
        {
            if (r.Status == RequestStatus.Removed)
            {
                items.Add(new AlertItemViewModel
                {
                    Category = AlertCategory.Requester, Tone = AlertTone.Crimson, Icon = "trash",
                    Title = "A request was removed by a moderator",
                    Detail = $"{r.Hospital}. Reason: {r.RemovalReason}",
                    OccurredAtUtc = r.RemovedAt ?? r.Deadline,
                    LinkController = "BloodRequest", LinkAction = "Details", LinkId = r.BloodRequestId, LinkLabel = "View request",
                });
            }
            else
            {
                items.Add(new AlertItemViewModel
                {
                    Category = AlertCategory.Requester, Tone = AlertTone.Amber, Icon = "clock",
                    Title = "A request expired",
                    Detail = $"{r.Hospital}. {r.Units} of {r.UnitsNeeded} units completed. Post a new request if you still need blood.",
                    OccurredAtUtc = r.Deadline,
                    LinkController = "BloodRequest", LinkAction = "Details", LinkId = r.BloodRequestId, LinkLabel = "View request",
                });
            }
        }

        foreach (var r in await MatchedWithDonationsAsync(userId, now))
        {
            var ready = r.Units >= r.UnitsNeeded;
            items.Add(new AlertItemViewModel
            {
                Category = AlertCategory.Requester, Tone = ready ? AlertTone.Amber : AlertTone.Teal, Icon = "list-checks",
                Title = ready ? "Ready to mark fulfilled" : "Donations in progress",
                Detail = $"{r.Hospital}. {r.Units} of {r.UnitsNeeded} units completed" + (ready ? ". Mark the request fulfilled when you are done." : "."),
                OccurredAtUtc = r.LastDonation, NeedsAttention = ready,
                LinkController = "BloodRequest", LinkAction = "Details", LinkId = r.BloodRequestId, LinkLabel = "View request",
            });
        }
        return items;
    }

    private sealed record MatchedRow(int BloodRequestId, string Hospital, int UnitsNeeded, int Units, DateTime LastDonation);

    /// <summary>The user's Matched, unexpired requests that already have at least one completed donation.</summary>
    private async Task<List<MatchedRow>> MatchedWithDonationsAsync(string userId, DateTime now)
    {
        var rows = await db.BloodRequests.AsNoTracking()
            .Where(r => r.RequesterId == userId && r.Status == RequestStatus.Matched && r.Deadline > now
                && r.DonationHistories.Any())
            .Select(r => new
            {
                r.BloodRequestId, r.Hospital, r.UnitsNeeded,
                Units = r.DonationHistories.Count,
                Last = r.DonationHistories.Max(h => h.CreatedAt),
            })
            .ToListAsync();
        return rows.Select(r => new MatchedRow(r.BloodRequestId, r.Hospital, r.UnitsNeeded, r.Units, r.Last)).ToList();
    }

    // ---- Donor ----

    private async Task<IEnumerable<AlertItemViewModel>> DonorAlertsAsync(string userId, DateTime now)
    {
        if (!await verifications.IsVerifiedAsync(userId)) return [];
        var profile = await profiles.GetForUserAsync(userId);
        if (profile is null) return [];

        var items = new List<AlertItemViewModel>();

        var donated = await db.DonationHistories.AsNoTracking()
            .Where(h => h.DonorProfileId == profile.DonorProfileId)
            .OrderByDescending(h => h.CreatedAt).Take(20)
            .Select(h => new { h.BloodRequestId, h.CreatedAt, h.Hospital })
            .ToListAsync();
        items.AddRange(donated.Select(h => new AlertItemViewModel
        {
            Category = AlertCategory.Donor, Tone = AlertTone.Ok, Icon = "droplet",
            Title = "Your donation was recorded",
            Detail = string.IsNullOrWhiteSpace(h.Hospital) ? "Thank you for giving blood." : $"{h.Hospital}. Thank you for giving blood.",
            OccurredAtUtc = h.CreatedAt,
            LinkController = "DonationHistory", LinkAction = "Mine", LinkLabel = "My donations",
        }));

        var next = await cooldown.GetNextEligibleDateAsync(profile.DonorProfileId);
        if (next is { } date)
        {
            var today = ManilaTime.DateOf(now);
            var lastDonation = donated.Count > 0 ? donated[0].CreatedAt : now;
            items.Add(date <= today
                ? new AlertItemViewModel
                {
                    Category = AlertCategory.Donor, Tone = AlertTone.Ok, Icon = "refresh",
                    Title = "You can donate again",
                    Detail = $"Your 3-month rest period ended on {date.LongDate()}.",
                    OccurredAtUtc = ManilaTime.ToUtc(date.ToDateTime(TimeOnly.MinValue)),
                    LinkController = "Donor", LinkAction = "Requests", LinkLabel = "Requests near me",
                }
                : new AlertItemViewModel
                {
                    Category = AlertCategory.Donor, Tone = AlertTone.Teal, Icon = "calendar",
                    Title = "Resting after your donation",
                    Detail = $"You can donate again on {date.LongDate()}.",
                    OccurredAtUtc = lastDonation,
                    LinkController = "DonationHistory", LinkAction = "Mine", LinkLabel = "My donations",
                });
        }

        var fresh = await NewCompatibleRequestCountAsync(userId);
        if (fresh > 0)
        {
            items.Add(new AlertItemViewModel
            {
                Category = AlertCategory.Donor, Tone = AlertTone.Crimson, Icon = "siren",
                Title = fresh == 1 ? "1 new request near you needs your blood type" : $"{fresh} new requests near you need your blood type",
                Detail = "Sorted by distance, nearest first. You have not responded to these yet.",
                OccurredAtUtc = now, NeedsAttention = true,
                LinkController = "Donor", LinkAction = "Requests", LinkLabel = "See requests",
            });
        }
        return items;
    }

    /// <summary>Compatible open requests the donor has not responded to. Reuses all the matching rules.</summary>
    private async Task<int> NewCompatibleRequestCountAsync(string userId)
    {
        var result = await donorRequests.GetAsync(userId, null);
        return result.Requests.Count(r => r.MyResponse is null);
    }
}
