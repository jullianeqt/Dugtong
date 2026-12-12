namespace Dugtong.Data;

/// <summary>
/// A generous bounding box around the Philippine archipelago, used to check blood bank and blood drive pins.
/// Accounts, addresses and requests stay limited to Metro Manila (<see cref="MetroManilaCities"/>).
/// </summary>
public static class PhilippinesBounds
{
    public const double MinLatitude = 4.5;
    public const double MaxLatitude = 21.2;
    public const double MinLongitude = 116.0;
    public const double MaxLongitude = 127.0;

    /// <summary>Roughly the middle of the archipelago; the default map centre.</summary>
    public const double CenterLatitude = 12.3;
    public const double CenterLongitude = 122.5;

    public static bool Contains(decimal lat, decimal lng) =>
        lat >= (decimal)MinLatitude && lat <= (decimal)MaxLatitude &&
        lng >= (decimal)MinLongitude && lng <= (decimal)MaxLongitude;
}
