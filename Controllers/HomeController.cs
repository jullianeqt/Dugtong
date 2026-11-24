using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Dugtong.ViewModels;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace Dugtong.Controllers
{
    public class HomeController : Controller
    {
        private readonly IBloodCompatibilityService _compatibility;

        public HomeController(IBloodCompatibilityService compatibility)
        {
            _compatibility = compatibility;
        }

        public IActionResult Index()
        {
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        public IActionResult Compatibility()
        {
            var types = Enum.GetValues<BloodType>();
            var cells = new Dictionary<(BloodType Donor, BloodType Recipient), bool>();
            foreach (var donor in types)
                foreach (var recipient in types)
                    cells[(donor, recipient)] = _compatibility.IsCompatible(donor, recipient);

            return View(new CompatibilityMatrixViewModel { BloodTypes = types, Cells = cells });
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
