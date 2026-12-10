using System.Security.Claims;
using Dugtong.Constants;
using Dugtong.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dugtong.Controllers;

public class DonationHistoryController(IDonationHistoryService history) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // GET /DonationHistory/Mine: donations the current user gave.
    [Authorize(Roles = Roles.User)]
    public async Task<IActionResult> Mine() => View(await history.GetMineAsync(UserId));

    // GET /DonationHistory/Received: donations completed for the current user's requests.
    [Authorize(Roles = Roles.User)]
    public async Task<IActionResult> Received() => View(await history.GetReceivedAsync(UserId));
}
