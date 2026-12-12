namespace Dugtong.Services;

/// <summary>
/// The <c>Maps</c> configuration section (decision D-25). Google Maps is used when <see cref="GoogleApiKey"/>
/// is set; otherwise maps fall back to Leaflet + OpenStreetMap and hospital search is unavailable.
/// </summary>
/// <remarks>
/// The key comes from User Secrets in development (<c>Maps:GoogleApiKey</c>) or the
/// <c>Maps__GoogleApiKey</c> environment variable in production. Never commit it and never log it.
/// </remarks>
public sealed class MapsOptions
{
    public const string SectionName = "Maps";
    public const string DefaultTileUrl = "https://tile.openstreetmap.org/{z}/{x}/{y}.png";

    /// <summary>Google's map ID for testing advanced markers. Use your own map ID in production.</summary>
    public const string DemoMapId = "DEMO_MAP_ID";

    /// <summary>Browser key for the Maps JavaScript API and Places API (New). Empty = Google is off.</summary>
    public string? GoogleApiKey { get; set; }

    /// <summary>Map ID (needed for advanced markers). Empty falls back to <see cref="DemoMapId"/>.</summary>
    public string? GoogleMapId { get; set; } = DemoMapId;

    /// <summary>Leaflet tile layer URL, used only when Google is off.</summary>
    public string? TileUrl { get; set; } = DefaultTileUrl;

    public bool UseGoogle => !string.IsNullOrWhiteSpace(GoogleApiKey);

    public string Provider => UseGoogle ? "google" : "leaflet";

    public string EffectiveMapId => string.IsNullOrWhiteSpace(GoogleMapId) ? DemoMapId : GoogleMapId.Trim();

    public string EffectiveTileUrl => string.IsNullOrWhiteSpace(TileUrl) ? DefaultTileUrl : TileUrl.Trim();
}
