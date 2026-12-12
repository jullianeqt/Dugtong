using System.Security.Claims;
using Dugtong.Constants;
using Dugtong.Services;
using Dugtong.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dugtong.Controllers;

[Authorize(Roles = Roles.User)]
public class AlertsController(IAlertService alerts) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? filter)
    {
        var category = Enum.TryParse<AlertCategory>(filter, true, out var c) && Enum.IsDefined(c) ? c : (AlertCategory?)null;
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return View(await alerts.GetAsync(userId, category));
    }
}
