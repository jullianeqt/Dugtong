using System.ComponentModel.DataAnnotations;

namespace Dugtong.ViewModels;

/// <summary>Coordinates posted by location.js. The server re-validates them against Metro Manila.</summary>
public class LocationInputModel
{
    [Required, Range(-90, 90)]
    public double? Latitude { get; set; }

    [Required, Range(-180, 180)]
    public double? Longitude { get; set; }
}
