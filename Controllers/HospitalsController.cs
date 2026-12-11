using Dugtong.Constants;
using Dugtong.Data;
using Dugtong.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dugtong.Controllers;

/// <summary>
/// Public hospital finder. The page renders a Leaflet + OpenStreetMap map limited to Metro Manila and loads the
/// bundled list of its hospitals and blood banks (wwwroot/data/hospitals-metro-manila.json); searching and
/// filtering happen in the browser. It never calls Google, even when a Maps key is configured.
/// </summary>
[AllowAnonymous]
public class HospitalsController : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        return View(new HospitalFinderViewModel
        {
            CanRequestBlood = User.Identity?.IsAuthenticated == true && User.IsInRole(Roles.User),
            CityNames = MetroManilaCities.Centroids.Keys.ToDictionary(c => (int)c, c => c.ToString()),
        });
    }
}
