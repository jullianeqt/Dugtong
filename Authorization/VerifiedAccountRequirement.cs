using Microsoft.AspNetCore.Authorization;

namespace Dugtong.Authorization;

/// <summary>The signed-in user must have an Approved latest account verification.</summary>
public sealed class VerifiedAccountRequirement : IAuthorizationRequirement;
