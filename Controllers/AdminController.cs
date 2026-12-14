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
    IBloodRequestService bloodRequests,
    IAdminDonationsService donations) : Controller
{
    public async Task<IActionResult> Index() =>
        View(new AdminDashboardViewModel
        {
            Stats = await dashboard.GetStatsAsync(),
            PendingPreview = (await queries.ListLatestAsync(VerificationStatus.Pending)).Take(5).ToList(),
        });

    [HttpGet("Admin/Donations")]
    public async Task<IActionResult> Donations(DateOnly? from, DateOnly? to)
    {
        string? error = null;
        if (!ModelState.IsValid)
        {
            error = "Enter valid dates.";
            from = to = null;
        }
        else if (donations.ValidateRange(from, to) == DonationRangeError.FromAfterTo)
            error = "The start date must be on or before the end date.";

        return View(new DonationsOverviewViewModel
        {
            From = from, To = to, RangeError = error,
            Report = error is null ? await donations.GetReportAsync(from, to) : new AdminDonationsReport([], 0, 0, false),
        });
    }

    [HttpGet("Admin/Donations/Export")]
    public async Task<IActionResult> ExportDonations(DateOnly? from, DateOnly? to)
    {
        if (!ModelState.IsValid || donations.ValidateRange(from, to) != DonationRangeError.None)
            return BadRequest("Invalid date range.");

        var csv = await donations.ExportCsvAsync(from, to);
        Response.Headers.CacheControl = "private, no-store";
        var name = $"dugtong-donations-{from?.ToString("yyyyMMdd") ?? "start"}-{to?.ToString("yyyyMMdd") ?? "latest"}.csv";
        return File(new System.Text.UTF8Encoding(true).GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv)).ToArray(),
            "text/csv; charset=utf-8", name);
    }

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
        switch (await dashboard.UnlockAsync(id))
        {
            case LockOutcome.Success: TempData["Success"] = "Account unlocked."; break;
            case LockOutcome.NotFound: return NotFound();
            default: TempData["Error"] = "That account cannot be unlocked."; break;
        }
        return RedirectToAction(nameof(Users));
    }

    [HttpPost("Admin/Users/{id}/Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string id)
    {
        switch (await dashboard.DeleteAsync(AdminId(), id))
        {
            case LockOutcome.Success: TempData["Success"] = "Account deleted. Its donation and request history is kept as \"Deleted user\"."; break;
            case LockOutcome.NotFound: return NotFound();
            default: TempData["Error"] = "That account cannot be deleted."; break;
        }
        return RedirectToAction(nameof(Users));
    }

    // Renders the temporary password directly (no redirect), so it is never put in TempData or a URL.
    [HttpPost("Admin/Users/{id}/ResetPassword"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(string id)
    {
        var result = await dashboard.ResetPasswordAsync(AdminId(), id);
        switch (result.Outcome)
        {
            case LockOutcome.Success:
                Response.Headers.CacheControl = "no-store";
                return View(new PasswordResetViewModel
                {
                    FullName = result.FullName!, Email = result.Email, TemporaryPassword = result.TemporaryPassword!,
                });
            case LockOutcome.NotFound: return NotFound();
            default:
                TempData["Error"] = "That account's password cannot be reset.";
                return RedirectToAction(nameof(Users));
        }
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
    public async Task<IActionResult> Verifications(VerificationStatus status = VerificationStatus.Pending, string? q = null)
    {
        if (!Enum.IsDefined(status)) status = VerificationStatus.Pending;
        return View(new VerificationListViewModel
        {
            Status = status,
            Q = q,
            Items = await queries.ListLatestAsync(status, q),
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
        try { stream = await files.OpenReadAsync(doc.StoredFileName); }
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
