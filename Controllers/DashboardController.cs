using System.Security.Claims;
using Dugtong.Constants;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Microsoft.AspNetCore.Mvc;

namespace Dugtong.Controllers;

// Requires sign-in via the global fallback authorization policy.
public class DashboardController : Controller
{
    private readonly IAccountModeService _modes;

    public DashboardController(IAccountModeService modes) => _modes = modes;

    public async Task<IActionResult> Index()
    {
        if (User.IsInRole(Roles.Admin))
            return RedirectToAction("Index", "Admin");

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var mode = await _modes.GetAsync(userId);
        return mode == AccountMode.Requester
            ? RedirectToAction("Dashboard", "BloodRequest")
            : RedirectToAction("Dashboard", "Donor");
    }
}
