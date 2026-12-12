using Dugtong.Constants;
using Dugtong.Services;
using Dugtong.ViewModels.Directory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dugtong.Controllers;

/// <summary>Admin management of the public directories: blood banks, blood drives and stories.</summary>
[Authorize(Roles = Roles.Admin)]
public class AdminContentController(
    IBloodBankService bloodBanks,
    IBloodDriveService bloodDrives,
    IStoryService stories) : Controller
{
    private const string BloodBankForm = "BloodBankForm";
    private const string BloodDriveForm = "BloodDriveForm";
    private const string StoryForm = "StoryForm";

    // ---- Blood banks ----

    [HttpGet("Admin/BloodBanks")]
    public async Task<IActionResult> BloodBanks() => View(await bloodBanks.ListAsync(null));

    [HttpGet("Admin/BloodBanks/New")]
    public IActionResult NewBloodBank() => FormView(BloodBankForm, new BloodBankFormViewModel(), null);

    [HttpPost("Admin/BloodBanks/New"), ValidateAntiForgeryToken]
    public async Task<IActionResult> NewBloodBank(BloodBankFormViewModel vm)
    {
        if (!ModelState.IsValid) return FormView(BloodBankForm, vm, null);
        return Saved(await bloodBanks.CreateAsync(vm), BloodBankForm, vm, null, "Blood bank added.", nameof(BloodBanks));
    }

    [HttpGet("Admin/BloodBanks/{id:int}/Edit")]
    public async Task<IActionResult> EditBloodBank(int id) =>
        await bloodBanks.FindAsync(id) is { } bank
            ? FormView(BloodBankForm, BloodBankFormViewModel.FromEntity(bank), id)
            : NotFound();

    [HttpPost("Admin/BloodBanks/{id:int}/Edit"), ValidateAntiForgeryToken]
    public async Task<IActionResult> EditBloodBank(int id, BloodBankFormViewModel vm)
    {
        if (!ModelState.IsValid) return FormView(BloodBankForm, vm, id);
        return Saved(await bloodBanks.UpdateAsync(id, vm), BloodBankForm, vm, id, "Blood bank updated.", nameof(BloodBanks));
    }

    [HttpPost("Admin/BloodBanks/{id:int}/Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteBloodBank(int id) =>
        Deleted(await bloodBanks.DeleteAsync(id), "Blood bank deleted.", "That blood bank no longer exists.", nameof(BloodBanks));

    // ---- Blood drives ----

    [HttpGet("Admin/BloodDrives")]
    public async Task<IActionResult> BloodDrives() => View(await bloodDrives.ListAllAsync());

    [HttpGet("Admin/BloodDrives/New")]
    public IActionResult NewBloodDrive() => FormView(BloodDriveForm, new BloodDriveFormViewModel(), null);

    [HttpPost("Admin/BloodDrives/New"), ValidateAntiForgeryToken]
    public async Task<IActionResult> NewBloodDrive(BloodDriveFormViewModel vm)
    {
        if (!ModelState.IsValid) return FormView(BloodDriveForm, vm, null);
        return Saved(await bloodDrives.CreateAsync(vm), BloodDriveForm, vm, null, "Blood drive posted.", nameof(BloodDrives));
    }

    [HttpGet("Admin/BloodDrives/{id:int}/Edit")]
    public async Task<IActionResult> EditBloodDrive(int id) =>
        await bloodDrives.FindAsync(id) is { } drive
            ? FormView(BloodDriveForm, BloodDriveFormViewModel.FromEntity(drive), id)
            : NotFound();

    [HttpPost("Admin/BloodDrives/{id:int}/Edit"), ValidateAntiForgeryToken]
    public async Task<IActionResult> EditBloodDrive(int id, BloodDriveFormViewModel vm)
    {
        if (!ModelState.IsValid) return FormView(BloodDriveForm, vm, id);
        return Saved(await bloodDrives.UpdateAsync(id, vm), BloodDriveForm, vm, id, "Blood drive updated.", nameof(BloodDrives));
    }

    [HttpPost("Admin/BloodDrives/{id:int}/Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteBloodDrive(int id) =>
        Deleted(await bloodDrives.DeleteAsync(id), "Blood drive deleted.", "That blood drive no longer exists.", nameof(BloodDrives));

    // ---- Stories ----

    [HttpGet("Admin/Stories")]
    public async Task<IActionResult> Stories() => View(await stories.ListAllAsync());

    [HttpGet("Admin/Stories/New")]
    public IActionResult NewStory() => FormView(StoryForm, new StoryFormViewModel(), null);

    [HttpPost("Admin/Stories/New"), ValidateAntiForgeryToken]
    public async Task<IActionResult> NewStory(StoryFormViewModel vm)
    {
        if (!ModelState.IsValid) return FormView(StoryForm, vm, null);
        return Saved(await stories.CreateAsync(vm), StoryForm, vm, null, "Story saved.", nameof(Stories));
    }

    [HttpGet("Admin/Stories/{id:int}/Edit")]
    public async Task<IActionResult> EditStory(int id) =>
        await stories.FindAsync(id) is { } story
            ? FormView(StoryForm, StoryFormViewModel.FromEntity(story), id)
            : NotFound();

    [HttpPost("Admin/Stories/{id:int}/Edit"), ValidateAntiForgeryToken]
    public async Task<IActionResult> EditStory(int id, StoryFormViewModel vm)
    {
        if (!ModelState.IsValid) return FormView(StoryForm, vm, id);
        return Saved(await stories.UpdateAsync(id, vm), StoryForm, vm, id, "Story updated.", nameof(Stories));
    }

    [HttpPost("Admin/Stories/{id:int}/Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteStory(int id) =>
        Deleted(await stories.DeleteAsync(id), "Story deleted.", "That story no longer exists.", nameof(Stories));

    // ---- Shared ----

    /// <summary>One view serves create and edit; <paramref name="id"/> is null when creating.</summary>
    private ViewResult FormView(string viewName, object vm, int? id)
    {
        ViewData["EntityId"] = id;
        return View(viewName, vm);
    }

    private IActionResult Saved(DirectoryResult result, string viewName, object vm, int? id, string success, string listAction)
    {
        switch (result.Outcome)
        {
            case DirectoryOutcome.Ok:
                TempData["Success"] = success;
                return RedirectToAction(listAction);
            case DirectoryOutcome.NotFound:
                return NotFound();
            default:
                foreach (var (field, message) in result.Errors)
                    ModelState.AddModelError(field, message);
                return FormView(viewName, vm, id);
        }
    }

    private RedirectToActionResult Deleted(bool deleted, string success, string missing, string listAction)
    {
        if (deleted) TempData["Success"] = success;
        else TempData["Error"] = missing;
        return RedirectToAction(listAction);
    }
}
