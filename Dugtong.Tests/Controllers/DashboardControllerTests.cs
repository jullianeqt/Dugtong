using System.Security.Claims;
using Dugtong.Constants;
using Dugtong.Controllers;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Dugtong.Tests.Controllers;

public class DashboardControllerTests
{
    private sealed class FakeModes(AccountMode mode) : IAccountModeService
    {
        public Task<AccountMode> GetAsync(string userId) => Task.FromResult(mode);
        public Task<AccountMode> SwitchAsync(string userId) => Task.FromResult(mode);
    }

    private static DashboardController Build(AccountMode mode, string role)
    {
        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "u1"), new Claim(ClaimTypes.Role, role)], "test");
        return new DashboardController(new FakeModes(mode))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }

    [TestCase(AccountMode.Donor, "Donor", "Dashboard")]
    [TestCase(AccountMode.Requester, "BloodRequest", "Dashboard")]
    public async Task Index_User_RedirectsByMode(AccountMode mode, string controller, string action)
    {
        var result = AssertEx.IsType<RedirectToActionResult>(await Build(mode, Roles.User).Index());
        Assert.That(result.ControllerName, Is.EqualTo(controller));
        Assert.That(result.ActionName, Is.EqualTo(action));
    }

    [Test]
    public async Task Index_Admin_RedirectsToAdmin()
    {
        var result = AssertEx.IsType<RedirectToActionResult>(await Build(AccountMode.Requester, Roles.Admin).Index());
        Assert.That(result.ControllerName, Is.EqualTo("Admin"));
        Assert.That(result.ActionName, Is.EqualTo("Index"));
    }

    [TestCase(typeof(DonorController), Roles.User)]
    [TestCase(typeof(AdminController), Roles.Admin)]
    public void Controllers_RequireTheirRole(Type controller, string role)
    {
        var attr = (AuthorizeAttribute)Attribute.GetCustomAttribute(controller, typeof(AuthorizeAttribute))!;
        Assert.That(attr.Roles, Is.EqualTo(role));
    }

    [Test]
    public void BloodRequestDashboard_RequiresUserRole()
    {
        var method = typeof(BloodRequestController).GetMethod(nameof(BloodRequestController.Dashboard))!;
        var attr = (AuthorizeAttribute)Attribute.GetCustomAttribute(method, typeof(AuthorizeAttribute))!;
        Assert.That(attr.Roles, Is.EqualTo(Roles.User));
    }

    [Test]
    public void HomeController_IsAnonymous()
    {
        Assert.That(Attribute.GetCustomAttribute(typeof(HomeController), typeof(AllowAnonymousAttribute)), Is.Not.Null);
    }
}
