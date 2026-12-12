using System.Text;
using Dugtong.Services;
using Dugtong.ViewModels.Directory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dugtong.Controllers;

/// <summary>Public blood drive listings: upcoming drives, one drive's details and its calendar file.</summary>
[AllowAnonymous]
public class BloodDrivesController(IBloodDriveService bloodDrives) : Controller
{
    [HttpGet("BloodDrives")]
    public async Task<IActionResult> Index()
    {
        return View(new BloodDriveListViewModel { Drives = await bloodDrives.ListUpcomingAsync() });
    }

    [HttpGet("BloodDrives/{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var drive = await bloodDrives.FindAsync(id);
        if (drive is null) return NotFound();

        return View(new BloodDriveDetailsViewModel { Drive = drive, HasEnded = bloodDrives.HasEnded(drive) });
    }

    /// <summary>An .ics file with one event, for "Add to calendar". Nothing about the visitor is stored.</summary>
    [HttpGet("BloodDrives/{id:int}/calendar.ics")]
    public async Task<IActionResult> Calendar(int id)
    {
        var drive = await bloodDrives.FindAsync(id);
        if (drive is null) return NotFound();

        var detailsUrl = Url.Action(nameof(Details), "BloodDrives", new { id }, Request.Scheme)!;
        var ics = bloodDrives.BuildCalendar(drive, detailsUrl);
        return File(Encoding.UTF8.GetBytes(ics), "text/calendar; charset=utf-8", $"blood-drive-{id}.ics");
    }
}
