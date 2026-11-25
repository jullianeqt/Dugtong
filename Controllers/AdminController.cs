using System.Security.Claims;
using Dugtong.Constants;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Dugtong.ViewModels.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dugtong.Controllers;

[Authorize(Roles = Roles.Admin)]
public class AdminController(
    IAdminVerificationQueryService queries,
    IAccountVerificationService verification,
    IFileStorageService files,
    IAdminDashboardService dashboard,
    IBloodRequestService bloodRequests) : Controller
{
    public async Task<IActionResult> Index() =>
        View(new AdminDashboardViewModel { Stats = await dashboard.GetStatsAsync() });

    [HttpGet("Admin/Users")]
    public async Task<IActionResult> Users(string? q, MetroManilaCity? city, BloodType? bloodType)
    {
        if (city is not null && !Enum.IsDefined(city.Value)) city = null;
        if (bloodType is not null && !Enum.IsDefined(bloodType.Value)) bloodType = null;
        return View(new UserListViewModel
        {
            Q = q, City = city, BloodType = bloodType,
            Users = await dashboard.ListUsersAsync(q, city, bloodType),
        });
    }

    [HttpPost("Admin/Users/{id}/Lock"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Lock(string id)
    {
        switch (await dashboard.LockAsync(AdminId(), id))
        {
            case LockOutcome.Success: TempData["Success"] = "Account locked."; break;
            case LockOutcome.NotFound: return NotFound();
            default: TempData["Error"] = "That account cannot be locked."; break;
        }
        return RedirectToAction(nameof(Users));
    }

    [HttpPost("Admin/Users/{id}/Unlock"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Unlock(string id)
    {
        if (await dashboard.UnlockAsync(id) == LockOutcome.NotFound) return NotFound();
        TempData["Success"] = "Account unlocked.";
        return RedirectToAction(nameof(Users));
    }

    [HttpGet("Admin/Requests")]
    public async Task<IActionResult> Requests(RequestStatus? status)
    {
        if (status is not null && !Enum.IsDefined(status.Value)) status = null;
        return View(new RequestModerationViewModel
        {
            Status = status,
            Items = await bloodRequests.ListForModerationAsync(status),
        });
    }

    [HttpPost("Admin/Requests/{id:int}/Remove"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int id, string? reason, RequestStatus? status)
    {
        var result = await bloodRequests.RemoveAsync(AdminId(), id, reason);
        switch (result.Outcome)
        {
            case RequestOutcome.Success: TempData["Success"] = "Request removed."; break;
            case RequestOutcome.NotFound: return NotFound();
            case RequestOutcome.Invalid:
                TempData["Error"] = string.Join(" ", result.ErrorList.Select(e => e.Message));
                break;
            default: TempData["Error"] = "Only open or matched requests can be removed."; break;
        }
        return RedirectToAction(nameof(Requests), new { status });
    }

    [HttpGet("Admin/Verifications")]
    public async Task<IActionResult> Verifications(VerificationStatus status = VerificationStatus.Pending)
    {
        if (!Enum.IsDefined(status)) status = VerificationStatus.Pending;
        return View(new VerificationListViewModel
        {
            Status = status,
            Items = await queries.ListLatestAsync(status),
            PendingCount = await queries.CountPendingAsync(),
        });
    }

    [HttpGet("Admin/Verifications/{id:int}")]
    public async Task<IActionResult> Review(int id)
    {
        var vm = await BuildReviewAsync(id, new ReviewDecisionViewModel());
        return vm is null ? NotFound() : View(vm);
    }

    [HttpGet("Admin/Document/{documentId:int}")]
    public async Task<IActionResult> Document(int documentId)
    {
        var doc = await queries.GetDocumentAsync(documentId);
        if (doc is null) return NotFound();

        Stream stream;
        try { stream = files.OpenRead(doc.StoredFileName); }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return NotFound(); }

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.ContentDisposition = "inline";
        return File(stream, doc.ContentType);
    }

    [HttpPost("Admin/Verifications/{id:int}/Approve"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id)
    {
        try
        {
            await verification.ApproveAsync(id, AdminId());
            TempData["Success"] = "Account approved.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Verifications));
    }

    [HttpPost("Admin/Verifications/{id:int}/Reject"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, [Bind(Prefix = "Decision")] ReviewDecisionViewModel decision)
    {
        if (!ModelState.IsValid)
        {
            var vm = await BuildReviewAsync(id, decision);
            return vm is null ? NotFound() : View(nameof(Review), vm);
        }
        try
        {
            await verification.RejectAsync(id, AdminId(), decision.Remarks.Trim());
            TempData["Success"] = "Account rejected.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Verifications));
    }

    private string AdminId() => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private async Task<VerificationReviewViewModel?> BuildReviewAsync(int id, ReviewDecisionViewModel decision)
    {
        var d = await queries.GetReviewAsync(id);
        if (d is null) return null;
        var v = d.Verification;
        return new VerificationReviewViewModel
        {
            VerificationId = v.AccountVerificationId,
            Status = v.Status,
            AttemptNumber = d.AttemptNumber,
            FullName = d.User.FullName,
            Email = d.User.Email,
            PhoneNumber = d.User.PhoneNumber,
            Address = d.User.AddressLine,
            City = d.User.City,
            DeclaredBloodType = v.DeclaredBloodType,
            SubmittedAtUtc = v.SubmittedAt,
            Remarks = v.Remarks,
            Decision = decision,
            Documents = v.Documents.OrderBy(x => x.DocumentType).Select(x => new ReviewDocumentViewModel(
                x.VerificationDocumentId, x.DocumentType, x.OriginalFileName, x.ContentType,
                x.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase),
                x.ContentType == "application/pdf")).ToList(),
            PreviousAttempts = d.PreviousAttempts.Select(p =>
                new PreviousAttemptViewModel(p.Status, p.SubmittedAt, p.DateVerified, p.Remarks)).ToList(),
        };
    }
}
