namespace Dugtong.Services;

public enum DirectoryOutcome
{
    Ok,
    /// <summary>No row with that id. Controllers map this to 404.</summary>
    NotFound,
    /// <summary>The input failed validation; see <see cref="DirectoryResult.Errors"/>.</summary>
    Invalid,
}

/// <summary>
/// Outcome of a blood bank, blood drive or story create/update. Errors are (field, message), where
/// field is the form ViewModel property name, ready for <c>ModelState.AddModelError</c>.
/// </summary>
public sealed record DirectoryResult(
    DirectoryOutcome Outcome,
    int? Id,
    IReadOnlyList<(string Field, string Message)> Errors)
{
    public static DirectoryResult Ok(int id) => new(DirectoryOutcome.Ok, id, []);

    public static DirectoryResult NotFound() => new(DirectoryOutcome.NotFound, null, []);

    public static DirectoryResult Invalid(IReadOnlyList<(string, string)> errors) => new(DirectoryOutcome.Invalid, null, errors);
}
