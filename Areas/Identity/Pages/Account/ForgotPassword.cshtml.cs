// Replaces the default Identity UI "Forgot password" page. No e-mail sender is configured for this app,
// so the default page would say "check your email" while nothing is sent. This page says what to do instead.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Dugtong.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class ForgotPasswordModel(IConfiguration configuration) : PageModel
{
    /// <summary>Optional "Support:Email" setting, shown as the contact for password help.</summary>
    public string? SupportEmail { get; private set; }

    public void OnGet()
    {
        var email = configuration["Support:Email"]?.Trim();
        SupportEmail = string.IsNullOrEmpty(email) ? null : email;
    }
}
