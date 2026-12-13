using System.Security.Claims;
using Dugtong.Constants;
using Dugtong.Helpers;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Dugtong.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dugtong.Controllers;

public class BloodRequestController(IBloodRequestService requests, IRequestDetailsService details) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [Authorize(Roles = Roles.User)]
    public async Task<IActionResult> Dashboard([FromServices] IDashboardService dashboards, string? tab)
    {
        var vm = await dashboards.BuildRequesterAsync(UserId);
        vm.Tab = RequesterDashboardViewModel.ParseTab(tab);
        return View(vm);
    }

    // Owner, admin, or a currently compatible donor; anyone else gets a 404 (decided in the service).
    [Authorize(Roles = $"{Roles.User},{Roles.Admin}")]
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var vm = await details.GetDetailsAsync(UserId, User.IsInRole(Roles.Admin), id);
        return vm is null ? NotFound() : View(vm);
    }

    [Authorize(Policy = Policies.VerifiedAccount)]
    [HttpGet]
    public IActionResult Create() => View(requests.NewForm());

    [Authorize(Policy = Policies.VerifiedAccount)]
    [HttpPost]
    public async Task<IActionResult> Create(BloodRequestViewModel vm, [FromServices] IBloodBankService bloodBanks)
    {
        if (!await SelectAvailableBloodBankAsync(vm, bloodBanks))
            return View(vm);

        if (!ModelState.IsValid)
            return View(vm);

        var result = await requests.CreateAsync(UserId, vm);
        if (result.Succeeded)
        {
            TempData["Success"] = "Your blood request was posted.";
            return RedirectToAction(nameof(Dashboard));
        }

        if (result.Outcome == RequestOutcome.NotVerified)
            return RedirectToAction("Index", "Verification");

        AddErrors(result);
        return View(vm);
    }

    // Ownership is enforced in the service query; someone else's request is a 404.
    [Authorize(Policy = Policies.VerifiedAccount)]
    [HttpGet]
    public async Task<IActionResult> Edit(int id, [FromServices] IBloodBankService bloodBanks)
    {
        var vm = await requests.GetForEditAsync(UserId, id);
        if (vm is null)
            return NotFound();

        // Prefer the stored link so a renamed bank stays selected; fall back to the name snapshot for old rows.
        var bank = vm.BloodBankId is { } bankId ? await bloodBanks.FindPublicAsync(bankId) : null;
        if (bank is null && vm.City is { } city)
            bank = await bloodBanks.FindPublicAsync(vm.Hospital, city.GetDisplayName());
        if (bank is not null)
        {
            vm.BloodBankId = bank.BloodBankId;
            vm.Hospital = bank.Name;
            vm.Latitude = bank.Latitude;
            vm.Longitude = bank.Longitude;
        }

        return View(vm);
    }

    [Authorize(Policy = Policies.VerifiedAccount)]
    [HttpPost]
    public async Task<IActionResult> Edit(int id, BloodRequestViewModel vm, [FromServices] IBloodBankService bloodBanks)
    {
        vm.BloodRequestId = id;
        if (!await SelectAvailableBloodBankAsync(vm, bloodBanks))
            return View(vm);

        if (!ModelState.IsValid)
            return View(vm);

        var result = await requests.UpdateAsync(UserId, id, vm);
        switch (result.Outcome)
        {
            case RequestOutcome.Success:
                TempData["Success"] = "Your blood request was updated.";
                return RedirectToAction(nameof(Dashboard));
            case RequestOutcome.NotFound:
                return NotFound();
            case RequestOutcome.NotVerified:
                return RedirectToAction("Index", "Verification");
            case RequestOutcome.InvalidState:
                TempData["Warning"] = "Only open requests can be edited.";
                return RedirectToAction(nameof(Dashboard));
            default:
                AddErrors(result);
                return View(vm);
        }
    }

    [Authorize(Policy = Policies.VerifiedAccount)]
    [HttpGet]
    public async Task<IActionResult> SearchBloodBanks(string? q, [FromServices] IBloodBankService bloodBanks)
    {
        var matches = await bloodBanks.SearchAsync(q);
        return Json(matches.Select(bank => new
        {
            id = bank.BloodBankId,
            name = bank.Name,
            address = bank.AddressLine,
            city = bank.City,
            cityValue = (int)Enum.GetValues<MetroManilaCity>().Single(c => c.GetDisplayName() == bank.City),
            latitude = bank.Latitude,
            longitude = bank.Longitude,
        }));
    }

    private async Task<bool> SelectAvailableBloodBankAsync(BloodRequestViewModel vm, IBloodBankService bloodBanks)
    {
        var bank = vm.BloodBankId is { } id ? await bloodBanks.FindPublicAsync(id) : null;
        if (bank is null)
        {
            ModelState.AddModelError(nameof(vm.BloodBankId), "Choose a blood bank from the available options.");
            return false;
        }

        var city = Enum.GetValues<MetroManilaCity>().Single(c => c.GetDisplayName() == bank.City);
        vm.Hospital = bank.Name;
        vm.City = city;
        vm.Latitude = bank.Latitude;
        vm.Longitude = bank.Longitude;
        ModelState.Remove(nameof(vm.Hospital));
        ModelState.Remove(nameof(vm.City));
        ModelState.Remove(nameof(vm.Latitude));
        ModelState.Remove(nameof(vm.Longitude));
        return true;
    }

    [Authorize(Policy = Policies.VerifiedAccount)]
    [HttpPost]
    public async Task<IActionResult> Cancel(int id, string? returnUrl)
    {
        var result = await requests.CancelAsync(UserId, id);
        if (result.Outcome == RequestOutcome.NotFound)
            return NotFound();

        if (result.Succeeded)
            TempData["Success"] = "The request was cancelled.";
        else
            TempData["Warning"] = "Only open or matched requests can be cancelled.";
        return RedirectBack(returnUrl, nameof(Dashboard), id);
    }

    // Owner or Admin. Never automatic (a request is fulfilled only when the requester says so).
    [Authorize(Roles = $"{Roles.User},{Roles.Admin}")]
    [HttpPost]
    public async Task<IActionResult> Fulfil(int id, string? returnUrl)
    {
        var isAdmin = User.IsInRole(Roles.Admin);
        var result = await requests.FulfilAsync(UserId, isAdmin, id);
        if (result.Outcome == RequestOutcome.NotFound)
            return NotFound();

        if (result.Succeeded)
            TempData["Success"] = "The request was marked as fulfilled.";
        else if (result.Outcome == RequestOutcome.PendingDonations)
            TempData["Warning"] = "Mark each accepted donor as completed, or cancel their acceptance, before marking the request fulfilled.";
        else
            TempData["Warning"] = "That request can no longer be marked as fulfilled.";
        // Admins have no requester dashboard; send them back to the request itself.
        return RedirectBack(returnUrl, isAdmin ? nameof(Details) : nameof(Dashboard), id);
    }

    private IActionResult RedirectBack(string? returnUrl, string fallbackAction, int id) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : fallbackAction == nameof(Details)
                ? RedirectToAction(nameof(Details), new { id })
                : RedirectToAction(fallbackAction);

    private void AddErrors(BloodRequestResult result)
    {
        foreach (var (field, message) in result.ErrorList)
            ModelState.AddModelError(field, message);
    }
}
