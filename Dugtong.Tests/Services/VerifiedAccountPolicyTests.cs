using System.Security.Claims;
using Dugtong.Authorization;
using Dugtong.Constants;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Dugtong.Tests.Services;

public class VerifiedAccountPolicyTests
{
    private sealed class FakeVerification(params string[] verifiedIds) : IAccountVerificationService
    {
        public Task<bool> IsVerifiedAsync(string userId) => Task.FromResult(verifiedIds.Contains(userId));
        public Task<AccountVerification?> GetLatestAsync(string userId) => throw new NotImplementedException();
        public Task CreatePendingAsync(string userId, BloodType declared, IEnumerable<StoredDocument> docs) => throw new NotImplementedException();
        public Task ApproveAsync(int verificationId, string adminId) => throw new NotImplementedException();
        public Task RejectAsync(int verificationId, string adminId, string remarks) => throw new NotImplementedException();
        public Task ResubmitAsync(string userId, BloodType declared, IEnumerable<StoredDocument> docs) => throw new NotImplementedException();
        public Task RequireReverificationAsync(string userId, BloodType newDeclared, IEnumerable<StoredDocument>? docs = null) => throw new NotImplementedException();
        public Task AttachDocumentsAsync(string userId, IEnumerable<StoredDocument> docs) => throw new NotImplementedException();
        public Task<VerificationDocument?> FindDocumentForViewerAsync(int documentId, string viewerId, bool isAdmin) => throw new NotImplementedException();
        public IQueryable<ApplicationUser> WhereVerified(IQueryable<ApplicationUser> users) => throw new NotImplementedException();
    }

    private static IAuthorizationService Build(params string[] verifiedIds)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IAccountVerificationService>(new FakeVerification(verifiedIds));
        services.AddAuthorization(o => o.AddPolicy(Policies.VerifiedAccount, p => p.RequireRole(Roles.User)
            .AddRequirements(new VerifiedAccountRequirement())));
        services.AddScoped<IAuthorizationHandler, VerifiedAccountHandler>();
        return services.BuildServiceProvider().GetRequiredService<IAuthorizationService>();
    }

    private static ClaimsPrincipal Principal(string id, params string[] roles)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, id) };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    [Test]
    public async Task VerifiedUser_Passes()
    {
        var result = await Build("u1").AuthorizeAsync(Principal("u1", Roles.User), null, Policies.VerifiedAccount);
        Assert.That(result.Succeeded, Is.True);
    }

    [Test]
    public async Task UnverifiedUser_IsBlocked_ByTheVerifiedRequirement()
    {
        var result = await Build("other").AuthorizeAsync(Principal("u1", Roles.User), null, Policies.VerifiedAccount);
        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Failure!.FailedRequirements.Any(r => r is VerifiedAccountRequirement), Is.True);
    }

    [Test]
    public async Task UserWithoutUserRole_IsBlocked()
    {
        var result = await Build("u1").AuthorizeAsync(Principal("u1"), null, Policies.VerifiedAccount);
        Assert.That(result.Succeeded, Is.False);
    }
}
