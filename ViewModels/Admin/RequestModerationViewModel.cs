using Dugtong.Models.Enums;
using Dugtong.Services;

namespace Dugtong.ViewModels.Admin;

public sealed class RequestModerationViewModel
{
    /// <summary>Null means all statuses.</summary>
    public RequestStatus? Status { get; init; }

    public IReadOnlyList<ModerationRequestRow> Items { get; init; } = [];
}
