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

    [HttpPost("Donor/Location")]
    public async Task<IActionResult> Location(LocationInputModel input)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "We could not read your location. Please try again.";
            return RedirectToAction(nameof(Dashboard));
        }

        switch (await profiles.SaveLocationAsync(UserId, input.Latitude!.Value, input.Longitude!.Value))
        {
            case LocationSaveResult.Saved:
                TempData["Success"] = "Your location was shared.";
                break;
            case LocationSaveResult.OutsideMetroManila:
                TempData["Error"] = "DUG+ONG currently covers Metro Manila only.";
                break;
            default:
                return NotFound();
        }
        return RedirectToAction(nameof(Dashboard));
    }

    [HttpPost("Donor/Location/Clear")]
    public async Task<IActionResult> ClearLocation()
    {
        if (!await profiles.ClearLocationAsync(UserId)) return NotFound();
        TempData["Success"] = "Your shared location was cleared. Your city will be used instead.";
        return RedirectToAction(nameof(Dashboard));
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
