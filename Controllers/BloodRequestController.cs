using Dugtong.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dugtong.Controllers;

[Authorize(Roles = Roles.User)]
public class BloodRequestController : Controller
{
    // Placeholder; real content arrives in a later issue.
    public IActionResult Dashboard() => View();
}
