using Dugtong.Services;
using Dugtong.ViewModels.Directory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dugtong.Controllers;

/// <summary>Public list of blood banks across the Philippines, with an optional city filter and a map.</summary>
[AllowAnonymous]
public class BloodBanksController(IBloodBankService bloodBanks) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? city)
    {
        var cities = await bloodBanks.CitiesAsync();
        city = city?.Trim();
        if (string.IsNullOrEmpty(city))
        {
            city = null;
        }
        else
        {
            // Use the stored spelling so the matching chip shows as current.
            city = cities.FirstOrDefault(c => string.Equals(c, city, StringComparison.OrdinalIgnoreCase)) ?? city;
        }

        return View(new BloodBankFinderViewModel
        {
            Banks = await bloodBanks.ListAsync(city),
            Cities = cities,
            City = city,
        });
    }
}
