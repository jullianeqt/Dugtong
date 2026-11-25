using System.Security.Claims;
using Dugtong.Constants;
using Dugtong.Services;
using Dugtong.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dugtong.Controllers;

[Authorize(Roles = Roles.User)]
public class VerificationController(IAccountVerificationService verification) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var latest = await verification.GetLatestAsync(CurrentUserId);
        if (latest is null)
            return View(model: null);
        return View(VerificationStatusViewModel.From(latest));
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
}
