using System.Security.Claims;
using Dugtong.Constants;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Dugtong.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Dugtong.Controllers;

[Authorize]
public class VerificationController(
    IAccountVerificationService verification,
    IFileStorageService files,
    ILogger<VerificationController> logger) : Controller
{
    [HttpGet]
    [Authorize(Roles = Roles.User)]
    public async Task<IActionResult> Index()
    {
        var latest = await verification.GetLatestAsync(CurrentUserId);
        if (latest is null)
            return View(model: null);
        return View(VerificationStatusViewModel.From(latest));
    }

    // ----- Resubmit after a rejection -----

    [HttpGet]
    [Authorize(Roles = Roles.User)]
    public async Task<IActionResult> Resubmit()
    {
        var latest = await verification.GetLatestAsync(CurrentUserId);
        if (latest is null || latest.Status != VerificationStatus.Rejected)
            return RedirectToAction(nameof(Index));

        ViewData["Remarks"] = latest.Remarks;
        return View(BuildForm(new ResubmitDocumentsViewModel { DeclaredBloodType = latest.DeclaredBloodType }, isAttach: false));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roles.User)]
    public async Task<IActionResult> Resubmit(ResubmitDocumentsViewModel model)
    {
        var latest = await verification.GetLatestAsync(CurrentUserId);
        if (latest is null || latest.Status != VerificationStatus.Rejected)
            return RedirectToAction(nameof(Index));

        ViewData["Remarks"] = latest.Remarks;   // shown again if the form is re-displayed
        ValidateUploads(model);
        if (!ModelState.IsValid)
            return View(BuildForm(model, isAttach: false));

        var declared = model.DeclaredBloodType!.Value;
        var ok = await SaveAndSubmitAsync(model, docs => verification.ResubmitAsync(CurrentUserId, declared, docs));
        if (!ok)
            return View(BuildForm(model, isAttach: false));

        TempData["Success"] = "Your documents were resubmitted and are waiting for review.";
        return RedirectToAction(nameof(Index));
    }

    // ----- Attach documents to an empty Pending submission (after a name / blood type change) -----

    [HttpGet]
    [Authorize(Roles = Roles.User)]
    public async Task<IActionResult> Attach()
    {
        var latest = await verification.GetLatestAsync(CurrentUserId);
        if (!NeedsDocuments(latest))
            return RedirectToAction(nameof(Index));

        return View(BuildForm(new ResubmitDocumentsViewModel { DeclaredBloodType = latest!.DeclaredBloodType }, isAttach: true));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roles.User)]
    public async Task<IActionResult> Attach(ResubmitDocumentsViewModel model)
    {
        var latest = await verification.GetLatestAsync(CurrentUserId);
        if (!NeedsDocuments(latest))
            return RedirectToAction(nameof(Index));

        // The declared blood type is fixed by the pending submission.
        model.DeclaredBloodType = latest!.DeclaredBloodType;
        ModelState.Remove(nameof(model.DeclaredBloodType));

        ValidateUploads(model);
        if (!ModelState.IsValid)
            return View(BuildForm(model, isAttach: true));

        var ok = await SaveAndSubmitAsync(model, docs => verification.AttachDocumentsAsync(CurrentUserId, docs));
        if (!ok)
            return View(BuildForm(model, isAttach: true));

        TempData["Success"] = "Your documents were submitted and are waiting for review.";
        return RedirectToAction(nameof(Index));
    }

    // ----- Owner-or-admin document streaming -----

    [HttpGet("Verification/Document/{documentId:int}")]
    public async Task<IActionResult> Document(int documentId)
    {
        var doc = await verification.FindDocumentForViewerAsync(documentId, CurrentUserId, User.IsInRole(Roles.Admin));
        if (doc is null)
            return NotFound();

        Stream stream;
        try
        {
            stream = await files.OpenReadAsync(doc.StoredFileName);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            logger.LogWarning("A verification document file is missing (document {DocumentId}).", documentId);
            return NotFound();
        }

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers.ContentDisposition = "inline";
        return File(stream, doc.ContentType);
    }

    // ----- helpers -----

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private static bool NeedsDocuments(AccountVerification? v) =>
        v is { Status: VerificationStatus.Pending } && v.Documents.Count == 0;

    private void ValidateUploads(ResubmitDocumentsViewModel model)
    {
        if (model.ProofType is { } proof && !proof.IsBloodTypeProof())
            ModelState.AddModelError(nameof(model.ProofType), "Please choose a valid blood type proof.");

        ValidateFile(model.GovernmentId, nameof(model.GovernmentId));
        ValidateFile(model.BloodTypeProof, nameof(model.BloodTypeProof));
    }

    private void ValidateFile(IFormFile? file, string key)
    {
        if (file is null)
            return; // [Required] already reports it
        var result = files.Validate(file);
        if (!result.IsValid)
            ModelState.AddModelError(key, result.Error ?? "Invalid file.");
    }

    /// <summary>Saves both files, runs the DB step, and deletes the files again if it fails.</summary>
    private async Task<bool> SaveAndSubmitAsync(ResubmitDocumentsViewModel model, Func<List<StoredDocument>, Task> submit)
    {
        var stored = new List<StoredFile>();
        try
        {
            stored.Add(await files.SaveAsync(model.GovernmentId!));
            stored.Add(await files.SaveAsync(model.BloodTypeProof!));
            await submit(
            [
                new StoredDocument(DocumentType.GovernmentId, stored[0]),
                new StoredDocument(model.ProofType!.Value, stored[1]),
            ]);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Document submission failed; cleaning up uploaded files.");
            foreach (var f in stored)
            {
                try { await files.DeleteAsync(f.StoredFileName); }
                catch (Exception delete) { logger.LogWarning(delete, "Could not delete an orphaned upload."); }
            }
            ModelState.AddModelError(string.Empty, "We could not submit your documents. Please try again.");
            return false;
        }
    }

    private static ResubmitDocumentsViewModel BuildForm(ResubmitDocumentsViewModel model, bool isAttach)
    {
        model.IsAttach = isAttach;
        model.BloodTypes = Enum.GetValues<BloodType>()
            .Select(b => new SelectListItem(b.GetDisplayName(), b.ToString())).ToList();
        model.ProofTypes = Enum.GetValues<DocumentType>()
            .Where(t => t.IsBloodTypeProof())
            .Select(t => new SelectListItem(t.GetDisplayName(), t.ToString())).ToList();
        return model;
    }
}
