using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Dugtong.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace Dugtong.Controllers
{
    [AllowAnonymous]
    public class HomeController : Controller
    {
        private readonly IBloodCompatibilityService _compatibility;
        private readonly IPublicStatsService _stats;

        public HomeController(IBloodCompatibilityService compatibility, IPublicStatsService stats)
        {
            _compatibility = compatibility;
            _stats = stats;
        }

        /// <param name="type">Selected type for the "Who can donate?" explorer (lets it work without JavaScript).</param>
        public async Task<IActionResult> Index(BloodType? type)
        {
            // Identity's default login redirect lands here, so send signed-in users to their dashboard.
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Dashboard");

            return View(new LandingViewModel
            {
                Stats = await _stats.GetAsync(HttpContext.RequestAborted),
                Explorer = CompatExplorerViewModel.From(_compatibility, type),
            });
        }

        public IActionResult Privacy()
        {
            return View();
        }

        public IActionResult Compatibility(BloodType? type)
        {
            var types = Enum.GetValues<BloodType>();
            var cells = new Dictionary<(BloodType Donor, BloodType Recipient), bool>();
            foreach (var donor in types)
                foreach (var recipient in types)
                    cells[(donor, recipient)] = _compatibility.IsCompatible(donor, recipient);

            return View(new CompatibilityMatrixViewModel
            {
                BloodTypes = types,
                Cells = cells,
                Explorer = CompatExplorerViewModel.From(_compatibility, type),
            });
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
