using Dugtong.Models;

namespace Dugtong.ViewModels.Directory;

/// <summary>The public list of published stories (/Stories).</summary>
public sealed class StoryListViewModel
{
    public IReadOnlyList<Story> Stories { get; set; } = [];
}
