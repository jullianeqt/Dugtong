using Dugtong.ViewModels;

namespace Dugtong.Services;

/// <summary>Builds the request details page for the owner, an admin, or a compatible donor.</summary>
public interface IRequestDetailsService
{
    /// <summary>
    /// Null (a 404) when the request is missing, or the viewer is not the owner, an admin, or a donor the request
    /// is currently compatible with. Applies expiry on read. Owners and admins get the privacy-safe donor list.
    /// </summary>
    Task<RequestDetailsViewModel?> GetDetailsAsync(string userId, bool isAdmin, int id);
}
