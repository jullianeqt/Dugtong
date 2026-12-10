using System.Security.Claims;
using Dugtong.Constants;
using Dugtong.Services;
using Dugtong.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dugtong.Controllers;

public class DonationResponseController(IDonationResponseService responses) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // POST /DonationResponse/Accept/{id}  (id = request id)
    [Authorize(Policy = Policies.VerifiedAccount)]
    [HttpPost]
    public async Task<IActionResult> Accept(int id, string? returnUrl)
    {
        var result = await responses.AcceptAsync(UserId, id);
        return Respond(result, returnUrl, "Donor", "Dashboard");
    }

    // POST /DonationResponse/Decline/{id}  (id = request id)
    [Authorize(Policy = Policies.VerifiedAccount)]
    [HttpPost]
    public async Task<IActionResult> Decline(int id, string? returnUrl)
    {
        var result = await responses.DeclineAsync(UserId, id);
        return Respond(result, returnUrl, "Donor", "Dashboard");
    }

    // POST /DonationResponse/Cancel/{id}  (id = response id). Donor of the response or owner of the request.
    // Not gated on verification: withdrawing (and hiding contact again) must stay possible for a donor
    // who is being re-verified. Ownership is enforced in DonationResponseService.CancelAsync.
    [Authorize(Roles = Roles.User)]
    [HttpPost]
    public async Task<IActionResult> Cancel(int id, string? returnUrl)
    {
        var result = await responses.CancelAsync(UserId, id);
        return Respond(result, returnUrl, "BloodRequest", "Dashboard");
    }

    // POST /DonationResponse/Complete/{id}  (id = response id). Request owner or Admin.
    [Authorize(Roles = $"{Roles.User},{Roles.Admin}")]
    [HttpPost]
    public async Task<IActionResult> Complete(int id, CompleteDonationViewModel vm, string? returnUrl)
    {
        if (!ModelState.IsValid)
        {
            TempData["Warning"] = "Enter a valid donation date.";
            return RedirectBack(returnUrl, "BloodRequest", "Dashboard");
        }

        var result = await responses.CompleteAsync(UserId, User.IsInRole(Roles.Admin), id, vm.DonationDate);
        return Respond(result, returnUrl, "BloodRequest", "Dashboard");
    }

    private IActionResult Respond(DonationResponseResult result, string? returnUrl, string controller, string action)
    {
        if (result.Outcome == ResponseOutcome.NotFound)
            return NotFound();
        if (result.Outcome == ResponseOutcome.NotVerified)
            return RedirectToAction("Index", "Verification");

        if (result.Succeeded)
            TempData["Success"] = result.Message;
        else
            TempData["Warning"] = result.Message;
        return RedirectBack(returnUrl, controller, action);
    }

    private IActionResult RedirectBack(string? returnUrl, string controller, string action) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(action, controller);
}
