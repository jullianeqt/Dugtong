using System.Security.Claims;
using Dugtong.Constants;
using Dugtong.Models.Enums;
using Microsoft.AspNetCore.Http;
using Dugtong.Services;
using Dugtong.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dugtong.Controllers;

[Authorize(Roles = Roles.User)]
public class DonorController(
    IDonorProfileService profiles,
    IAccountVerificationService verifications,
    IDonationCooldownService cooldown,
    IFileStorageService files,
    IDonorRequestsService requests) : Controller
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

    // No VerifiedAccount policy: unverified users get the "pending verification" panel from the view.
    [HttpGet]
    public async Task<IActionResult> Requests(double? maxKm)
        => View(await requests.GetAsync(UserId, maxKm));

    [HttpGet("Donor/Profile/Edit")]
    public async Task<IActionResult> EditProfile()
    {
        var profile = await profiles.GetForUserAsync(UserId);
        if (profile is null) return NotFound();
        return View(new ProfileEditViewModel
        {
            FullName = profile.User.FullName,
            PhoneNumber = profile.User.PhoneNumber ?? "",
            AddressLine = profile.User.AddressLine,
            City = profile.User.City,
            BloodType = profile.BloodType,
            IsVerified = await verifications.IsVerifiedAsync(UserId),
        });
    }

    [HttpPost("Donor/Profile/Edit")]
    public async Task<IActionResult> EditProfile(ProfileEditViewModel model)
    {
        var profile = await profiles.GetForUserAsync(UserId);
        if (profile is null) return NotFound();

        model.IsVerified = await verifications.IsVerifiedAsync(UserId);
        if (!model.IsVerified)
        {
            // Blood type is decided by the pending verification, not by this form.
            model.BloodType = profile.BloodType;
            ModelState.Remove(nameof(model.BloodType));
        }
        if (!ModelState.IsValid) return View(model);

        var update = new ProfileUpdate(model.FullName, model.PhoneNumber, model.AddressLine,
            model.City!.Value, model.BloodType!.Value);

        var stored = new List<StoredFile>();
        IReadOnlyList<StoredDocument>? docs = null;
        if (await profiles.RequiresReverificationAsync(UserId, model.FullName, model.BloodType.Value))
        {
            model.NeedsReverification = true;
            if (!model.ConfirmReverification)
            {
                // First step: show the confirm + upload section, save nothing.
                ModelState.Clear();
                return View(model);
            }

            if (model.ProofType is not { } proof || !proof.IsBloodTypeProof())
                ModelState.AddModelError(nameof(model.ProofType), "Please choose a valid blood type proof.");
            ValidateFile(model.GovernmentId, nameof(model.GovernmentId), "Please upload your government ID.");
            ValidateFile(model.BloodTypeProof, nameof(model.BloodTypeProof), "Please upload your blood type proof file.");
            if (!ModelState.IsValid) return View(model);

            try
            {
                stored.Add(await files.SaveAsync(model.GovernmentId!));
                stored.Add(await files.SaveAsync(model.BloodTypeProof!));
                docs =
                [
                    new StoredDocument(DocumentType.GovernmentId, stored[0]),
                    new StoredDocument(model.ProofType!.Value, stored[1]),
                ];
            }
            catch
            {
                foreach (var f in stored) files.Delete(f.StoredFileName);
                throw;
            }
        }

        ProfileUpdateResult result;
        try
        {
            result = await profiles.UpdateProfileAsync(UserId, update, docs);
        }
        catch
        {
            foreach (var f in stored) files.Delete(f.StoredFileName);
            throw;
        }

        switch (result)
        {
            case ProfileUpdateResult.Saved:
                TempData["Success"] = "Your profile was updated.";
                break;
            case ProfileUpdateResult.ReverificationStarted:
                TempData["Success"] = "Profile updated. Your account is awaiting re-verification by an admin.";
                break;
            default:
                foreach (var f in stored) files.Delete(f.StoredFileName);
                return NotFound();
        }
        return RedirectToAction(nameof(Dashboard));
    }

    private void ValidateFile(IFormFile? file, string key, string requiredMessage)
    {
        if (file is null)
        {
            ModelState.AddModelError(key, requiredMessage);
            return;
        }
        var result = files.Validate(file);
        if (!result.IsValid)
            ModelState.AddModelError(key, result.Error ?? "Invalid file.");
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
