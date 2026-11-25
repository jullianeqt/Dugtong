namespace Dugtong.Constants;

/// <summary>Authorization policy names. Never hard-code these strings elsewhere.</summary>
public static class Policies
{
    /// <summary>A signed-in User whose latest verification is Approved. Independent of the active mode.</summary>
    public const string VerifiedAccount = "VerifiedAccount";
}
