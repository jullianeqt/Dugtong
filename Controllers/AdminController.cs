using Dugtong.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dugtong.Controllers;

[Authorize(Roles = Roles.Admin)]
public class AdminController : Controller
{
    // Placeholder; real content arrives in a later issue.
    public IActionResult Index() => View();
}
