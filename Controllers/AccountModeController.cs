using System.Security.Claims;
using Dugtong.Constants;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dugtong.Controllers;

[Authorize(Roles = Roles.User)]
public class AccountModeController : Controller
{
    private readonly IAccountModeService _modes;

    public AccountModeController(IAccountModeService modes) => _modes = modes;

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Switch()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var mode = await _modes.SwitchAsync(userId);
        TempData["Success"] = $"Switched to {mode} mode.";
        return mode == AccountMode.Donor
            ? RedirectToAction("Dashboard", "Donor")
            : RedirectToAction("Dashboard", "BloodRequest");
    }
}
