namespace Dugtong.ViewModels;

/// <summary>The public hospital finder (/Hospitals). Results come from Google Places in the browser.</summary>
public sealed class HospitalFinderViewModel
{
    /// <summary>False when Maps:GoogleApiKey is empty: the page explains that search is not set up.</summary>
    public bool GoogleConfigured { get; init; }

    /// <summary>Signed-in members get a "Request blood at this hospital" link on each result.</summary>
    public bool CanRequestBlood { get; init; }

    public IReadOnlyList<CityOption> Cities { get; init; } = [];

    /// <param name="Id">MetroManilaCity value.</param>
    /// <param name="Name">MetroManilaCity enum name (used in the request-form link).</param>
    /// <param name="Label">Display name.</param>
    public sealed record CityOption(int Id, string Name, string Label, double Latitude, double Longitude);
}
