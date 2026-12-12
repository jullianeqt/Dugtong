using Dugtong.Models;
using Dugtong.ViewModels.Directory;

namespace Dugtong.Services;

/// <summary>Admin-posted stories with an optional credited photo. Role checks belong to the controller.</summary>
public interface IStoryService
{
    /// <summary>Published stories only, newest publication first.</summary>
    Task<IReadOnlyList<Story>> ListPublishedAsync();

    /// <summary>Every story, published or not, newest first (admin view).</summary>
    Task<IReadOnlyList<Story>> ListAllAsync();

    Task<Story?> FindAsync(int id);

    Task<DirectoryResult> CreateAsync(StoryFormViewModel vm);

    /// <summary>PublishedAt is set the first time the story is published and cleared when it is unpublished.</summary>
    Task<DirectoryResult> UpdateAsync(int id, StoryFormViewModel vm);

    /// <summary>False when no story has that id.</summary>
    Task<bool> DeleteAsync(int id);
}
