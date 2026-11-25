using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Dugtong.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Dugtong.Areas.Identity.Pages.Account;

public class RegisterModel : PageModel
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IFileStorageService _files;

    public RegisterModel(SignInManager<ApplicationUser> signInManager, IFileStorageService files)
    {
        _signInManager = signInManager;
        _files = files;
    }

    [BindProperty]
    public RegisterInputModel Input { get; set; } = new();

    public string? ReturnUrl { get; set; }

    public IReadOnlyList<SelectListItem> Cities { get; private set; } = [];
    public IReadOnlyList<SelectListItem> BloodTypes { get; private set; } = [];
    public IReadOnlyList<SelectListItem> ProofTypes { get; private set; } = [];

    public IActionResult OnGet(string? returnUrl = null)
    {
        if (_signInManager.IsSignedIn(User))
            return LocalRedirect("~/");

        ReturnUrl = returnUrl;
        LoadOptions();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        ReturnUrl = returnUrl;
        LoadOptions();

        if (Input.ProofType is { } proof && !proof.IsBloodTypeProof())
            ModelState.AddModelError("Input.ProofType", "Please choose a valid blood type proof.");

        ValidateFile(Input.GovernmentId, "Input.GovernmentId");
        ValidateFile(Input.BloodTypeProof, "Input.BloodTypeProof");

        if (!ModelState.IsValid)
            return Page();

        // Persisting the account is implemented in #17.
        await Task.CompletedTask;
        return Page();
    }

    private void ValidateFile(IFormFile? file, string key)
    {
        // A missing file is already reported by [Required].
        if (file is null)
            return;
        var result = _files.Validate(file);
        if (!result.IsValid)
            ModelState.AddModelError(key, result.Error ?? "Invalid file.");
    }

    private void LoadOptions()
    {
        Cities = Enum.GetValues<MetroManilaCity>()
            .Select(c => new SelectListItem(c.GetDisplayName(), c.ToString())).ToList();
        BloodTypes = Enum.GetValues<BloodType>()
            .Select(b => new SelectListItem(b.GetDisplayName(), b.ToString())).ToList();
        ProofTypes = Enum.GetValues<DocumentType>()
            .Where(t => t.IsBloodTypeProof())
            .Select(t => new SelectListItem(t.GetDisplayName(), t.ToString())).ToList();
    }
}
