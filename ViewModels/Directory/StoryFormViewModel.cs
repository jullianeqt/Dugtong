using System.ComponentModel.DataAnnotations;
using Dugtong.Models;

namespace Dugtong.ViewModels.Directory;

/// <summary>Admin create/edit form for a story.</summary>
public sealed class StoryFormViewModel
{
    [Required, StringLength(150)]
    public string Title { get; set; } = "";

    [Required, StringLength(1500)]
    public string Body { get; set; } = "";

    /// <summary>Optional. Must be a key from <c>Photos.All</c>; the service checks it.</summary>
    [Display(Name = "Photo")]
    public string? PhotoKey { get; set; }

    [Display(Name = "Published")]
    public bool IsPublished { get; set; }

    public static StoryFormViewModel FromEntity(Story story) => new()
    {
        Title = story.Title,
        Body = story.Body,
        PhotoKey = story.PhotoKey,
        IsPublished = story.IsPublished,
    };
}
