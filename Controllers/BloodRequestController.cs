using System.Security.Claims;
using Dugtong.Constants;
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
    public IActionResult Create(string? hospital, decimal? lat, decimal? lng, string? city)
    {
        // Prefill from the hospital finder. The service ignores invalid values; the query values must not leak into
        // the form through ModelState (Hospital/City keys match case-insensitively), so the form shows the model.
        ModelState.Clear();
        return View(requests.NewForm(hospital, lat, lng, city));
    }

    [Authorize(Policy = Policies.VerifiedAccount)]
    [HttpPost]
    public async Task<IActionResult> Create(BloodRequestViewModel vm)
    {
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
    public async Task<IActionResult> Edit(int id)
    {
        var vm = await requests.GetForEditAsync(UserId, id);
        return vm is null ? NotFound() : View(vm);
    }

    [Authorize(Policy = Policies.VerifiedAccount)]
    [HttpPost]
    public async Task<IActionResult> Edit(int id, BloodRequestViewModel vm)
    {
        vm.BloodRequestId = id;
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
    [HttpPost]
    public async Task<IActionResult> Cancel(int id, string? returnUrl)
    {
        var result = await requests.CancelAsync(UserId, id);
        if (result.Outcome == RequestOutcome.NotFound)
            return NotFound();

        if (result.Succeeded)
            TempData["Success"] = "The request was cancelled.";
        else
            TempData["Warning"] = "Only open requests can be cancelled.";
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
