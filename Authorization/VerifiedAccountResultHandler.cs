using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace Dugtong.Authorization;

/// <summary>
/// Sends signed-in but unverified users to /Verification with a message instead of a raw 403.
/// Everything else uses the default behaviour.
/// </summary>
public class VerifiedAccountResultHandler : IAuthorizationMiddlewareResultHandler
{
    public const string Message = "Your account must be verified before you can do that.";

    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(
        RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Forbidden
            && authorizeResult.AuthorizationFailure?.FailedRequirements.OfType<VerifiedAccountRequirement>().Any() == true)
        {
            var tempData = context.RequestServices.GetRequiredService<ITempDataDictionaryFactory>().GetTempData(context);
            tempData["Warning"] = Message;
            tempData.Save();
            context.Response.Redirect("/Verification");
            return;
        }

        await _default.HandleAsync(next, context, policy, authorizeResult);
    }
}
