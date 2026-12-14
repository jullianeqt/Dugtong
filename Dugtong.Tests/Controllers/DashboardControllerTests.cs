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

    [Theory]
    [InlineData(AccountMode.Donor, "Donor", "Dashboard")]
    [InlineData(AccountMode.Requester, "BloodRequest", "Dashboard")]
    public async Task Index_User_RedirectsByMode(AccountMode mode, string controller, string action)
    {
        var result = Assert.IsType<RedirectToActionResult>(await Build(mode, Roles.User).Index());
        Assert.Equal(controller, result.ControllerName);
        Assert.Equal(action, result.ActionName);
    }

    [Fact]
    public async Task Index_Admin_RedirectsToAdmin()
    {
        var result = Assert.IsType<RedirectToActionResult>(await Build(AccountMode.Requester, Roles.Admin).Index());
        Assert.Equal("Admin", result.ControllerName);
        Assert.Equal("Index", result.ActionName);
    }

    [Theory]
    [InlineData(typeof(DonorController), Roles.User)]
    [InlineData(typeof(AdminController), Roles.Admin)]
    public void Controllers_RequireTheirRole(Type controller, string role)
    {
        var attr = (AuthorizeAttribute)Attribute.GetCustomAttribute(controller, typeof(AuthorizeAttribute))!;
        Assert.Equal(role, attr.Roles);
    }

    [Fact]
    public void BloodRequestDashboard_RequiresUserRole()
    {
        var method = typeof(BloodRequestController).GetMethod(nameof(BloodRequestController.Dashboard))!;
        var attr = (AuthorizeAttribute)Attribute.GetCustomAttribute(method, typeof(AuthorizeAttribute))!;
        Assert.Equal(Roles.User, attr.Roles);
    }

    [Fact]
    public void HomeController_IsAnonymous()
    {
        Assert.NotNull(Attribute.GetCustomAttribute(typeof(HomeController), typeof(AllowAnonymousAttribute)));
    }
}
