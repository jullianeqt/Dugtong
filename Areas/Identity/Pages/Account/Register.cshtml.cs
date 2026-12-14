using Dugtong.Constants;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Dugtong.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class RegisterModel : PageModel
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;
    private readonly IFileStorageService _files;
    private readonly IAccountVerificationService _verifications;
    private readonly ILogger<RegisterModel> _logger;

    public RegisterModel(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        ApplicationDbContext db,
        IFileStorageService files,
        IAccountVerificationService verifications,
        ILogger<RegisterModel> logger)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _db = db;
        _files = files;
        _verifications = verifications;
        _logger = logger;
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

        Input.Email = Input.Email?.Trim().ToLowerInvariant() ?? "";
        if (ModelState.IsValid && await GmailInboxTakenAsync(Input.Email))
            ModelState.AddModelError("Input.Email", "An account with this email already exists.");

        if (!ModelState.IsValid)
            return Page();

        var stored = new List<StoredFile>();
        try
        {
            stored.Add(await _files.SaveAsync(Input.GovernmentId!));
            stored.Add(await _files.SaveAsync(Input.BloodTypeProof!));

            // Azure SQL (serverless) can drop the first connection after an idle pause, so the SQL Server
            // provider retries transient failures. A retrying strategy needs the whole transaction inside
            // ExecuteAsync; each attempt starts from a clean change tracker.
            var strategy = _db.Database.CreateExecutionStrategy();
            var (user, errors) = await strategy.ExecuteAsync(async () =>
            {
                _db.ChangeTracker.Clear();
                await using var tx = await _db.Database.BeginTransactionAsync();

                var newUser = new ApplicationUser
                {
                    FullName = Input.FullName.Trim(),
                    Email = Input.Email,
                    UserName = Input.Email,
                    PhoneNumber = Input.PhoneNumber,
                    AddressLine = Input.AddressLine.Trim(),
                    City = Input.City!.Value,
                    ActiveMode = AccountMode.Donor,
                    CreatedAt = DateTime.UtcNow,
                };

                var create = await _userManager.CreateAsync(newUser, Input.Password);
                if (!create.Succeeded)
                {
                    await tx.RollbackAsync();
                    return ((ApplicationUser?)null, create.Errors);
                }

                var role = await _userManager.AddToRoleAsync(newUser, Roles.User);
                if (!role.Succeeded)
                    throw new InvalidOperationException("Could not assign the User role.");

                var now = DateTime.UtcNow;
                _db.DonorProfiles.Add(new DonorProfile
                {
                    UserId = newUser.Id,
                    BloodType = Input.BloodType!.Value,
                    IsAvailable = true,
                    CreatedAt = now,
                    UpdatedAt = now,
                });
                await _db.SaveChangesAsync();

                await _verifications.CreatePendingAsync(
                    newUser.Id,
                    Input.BloodType!.Value,
                    [
                        new StoredDocument(DocumentType.GovernmentId, stored[0]),
                        new StoredDocument(Input.ProofType!.Value, stored[1]),
                    ]);

                await tx.CommitAsync();
                return ((ApplicationUser?)newUser, Enumerable.Empty<IdentityError>());
            });

            if (user is null)
            {
                await CleanUpAsync(stored);
                foreach (var error in errors)
                    ModelState.AddModelError(string.Empty, error.Description);
                return Page();
            }

            _logger.LogInformation("New account registered and queued for verification.");

            await _signInManager.SignInAsync(user, isPersistent: false);
            return LocalRedirect("~/Dashboard");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Registration failed; rolled back.");
            await CleanUpAsync(stored);
            ModelState.AddModelError(string.Empty,
                "We could not create your account. Please try again.");
            return Page();
        }
    }

    private async Task CleanUpAsync(IEnumerable<StoredFile> stored)
    {
        foreach (var file in stored)
        {
            try { await _files.DeleteAsync(file.StoredFileName); }
            catch (Exception ex) { _logger.LogWarning(ex, "Could not delete an orphaned upload."); }
        }
    }

    /// <summary>
    /// Gmail ignores dots in the username, so "juan.dc@gmail.com" and "juandc@gmail.com" are one inbox.
    /// Compares dot-less normalized emails so the same inbox cannot register twice.
    /// </summary>
    private Task<bool> GmailInboxTakenAsync(string email)
    {
        var canonical = email.ToUpperInvariant().Replace(".", "");
        return _db.Users.AnyAsync(u => u.NormalizedEmail != null && u.NormalizedEmail.Replace(".", "") == canonical);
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
