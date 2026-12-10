using Dugtong.Constants;
using Dugtong.Data;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Dugtong.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Dugtong.Controllers;

/// <summary>
/// Public hospital finder (D-25). The page only renders the search UI; hospital results are fetched in the
/// browser from Google Places with the site's restricted browser key. Without a key it explains that search
/// is not set up and never shows made-up results.
/// </summary>
[AllowAnonymous]
public class HospitalsController : Controller
{
    private readonly MapsOptions _maps;

    public HospitalsController(IOptions<MapsOptions> maps)
    {
        _maps = maps.Value;
    }

    [HttpGet]
    public IActionResult Index()
    {
        var cities = MetroManilaCities.Centroids
            .Select(c => new HospitalFinderViewModel.CityOption((int)c.Key, c.Key.ToString(), c.Key.GetDisplayName(), c.Value.Latitude, c.Value.Longitude))
            .OrderBy(c => c.Label, StringComparer.Ordinal)
            .ToList();

        return View(new HospitalFinderViewModel
        {
            GoogleConfigured = _maps.UseGoogle,
            CanRequestBlood = User.Identity?.IsAuthenticated == true && User.IsInRole(Roles.User),
            Cities = cities,
        });
    }
}
