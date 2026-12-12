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

        private readonly IConfiguration _configuration;

        public HomeController(IBloodCompatibilityService compatibility, IPublicStatsService stats, IConfiguration configuration)
        {
            _compatibility = compatibility;
            _stats = stats;
            _configuration = configuration;
        }

        /// <summary>Help Center. The contact address comes from the optional "Support:Email" setting.</summary>
        public IActionResult Help()
        {
            var email = _configuration["Support:Email"]?.Trim();
            return View(new HelpViewModel { SupportEmail = string.IsNullOrEmpty(email) ? null : email });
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

        public IActionResult Safety()
        {
            return View();
        }

        public IActionResult Terms()
        {
            return View();
        }

        /// <summary>Credits for the documentary photos used across the site (see <see cref="Helpers.Photos"/>).</summary>
        public IActionResult Credits()
        {
            return View(Helpers.Photos.All);
        }

        /// <summary>"Can I donate?" guide. Answered in the browser; nothing is posted or stored.</summary>
        public IActionResult Eligibility()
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
