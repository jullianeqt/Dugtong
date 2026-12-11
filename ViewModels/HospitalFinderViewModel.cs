namespace Dugtong.ViewModels;

/// <summary>
/// The public hospital finder (/Hospitals). Results come from the bundled OpenStreetMap file
/// (wwwroot/data/hospitals-metro-manila.json) and are filtered in the browser.
/// </summary>
public sealed class HospitalFinderViewModel
{
    /// <summary>Signed-in members get a "Request blood" link on each result.</summary>
    public bool CanRequestBlood { get; init; }

    /// <summary>MetroManilaCity value -> enum name, for the request-form link's city parameter.</summary>
    public IReadOnlyDictionary<int, string> CityNames { get; init; } = new Dictionary<int, string>();
}
