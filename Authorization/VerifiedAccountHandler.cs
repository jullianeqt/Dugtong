using System.Security.Claims;
using Dugtong.Services;
using Microsoft.AspNetCore.Authorization;

namespace Dugtong.Authorization;

public class VerifiedAccountHandler(IAccountVerificationService verification)
    : AuthorizationHandler<VerifiedAccountRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, VerifiedAccountRequirement requirement)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
            return;

        if (await verification.IsVerifiedAsync(userId))
            context.Succeed(requirement);
    }
}
