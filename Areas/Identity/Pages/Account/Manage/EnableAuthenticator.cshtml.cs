using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Dugtong.Areas.Identity.Pages.Account.Manage;

[Authorize]
public sealed class EnableAuthenticatorModel : PageModel
{
    public IActionResult OnGet() => RedirectToPage("./Index");
}
