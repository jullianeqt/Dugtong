using System.ComponentModel.DataAnnotations;

namespace Dugtong.Models;

/// <summary>
/// A short story posted by admins on the public /Stories page, with an optional photo from <c>Photos.All</c>.
/// </summary>
public class Story
{
    public int StoryId { get; set; }

    [MaxLength(150)]
    public string Title { get; set; } = "";

    [MaxLength(1500)]
    public string Body { get; set; } = "";

    /// <summary>A <c>PhotoInfo.Key</c> from <c>Photos.All</c>, or null for no photo.</summary>
    [MaxLength(40)]
    public string? PhotoKey { get; set; }

    public bool IsPublished { get; set; }

    /// <summary>UTC. Set the first time the story is published; cleared when it is unpublished.</summary>
    public DateTime? PublishedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}
