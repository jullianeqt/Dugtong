using System.Security.Claims;
using Dugtong.Constants;
using Dugtong.Services;
using Dugtong.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dugtong.Controllers;

[Authorize(Roles = Roles.User)]
public class DonorController(
    IDonorProfileService profiles,
    IAccountVerificationService verifications,
    IDonationCooldownService cooldown) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<IActionResult> Dashboard()
    {
        var profile = await profiles.GetForUserAsync(UserId);
        if (profile is null) return NotFound();

        var latest = await verifications.GetLatestAsync(UserId);
        var next = await cooldown.GetNextEligibleDateAsync(profile.DonorProfileId);
        var inCooldown = await cooldown.IsInCooldownAsync(profile.DonorProfileId);

        return View(new DonorDashboardViewModel
        {
            FullName = profile.User.FullName,
            BloodType = profile.BloodType,
            City = profile.User.City,
            IsAvailable = profile.IsAvailable,
            VerificationStatus = latest?.Status,
            NextEligibleDate = next,
            InCooldown = inCooldown,
            LocationUpdatedAtUtc = profile.User.LocationUpdatedAt,
        });
    }

    // Always acts on the signed-in user's own profile; no id is accepted from the client.
    [HttpPost]
    public async Task<IActionResult> ToggleAvailability()
    {
        var now = await profiles.ToggleAvailabilityAsync(UserId);
        if (now is null) return NotFound();
        TempData["Success"] = now.Value
            ? "You are now available to donate."
            : "You are now marked as unavailable.";
        return RedirectToAction(nameof(Dashboard));
    }
}
