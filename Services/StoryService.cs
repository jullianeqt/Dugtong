using Dugtong.Data;
using Dugtong.Helpers;
using Dugtong.Models;
using Dugtong.ViewModels.Directory;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class StoryService(ApplicationDbContext db, TimeProvider timeProvider) : IStoryService
{
    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    public async Task<IReadOnlyList<Story>> ListPublishedAsync() =>
        await db.Stories.AsNoTracking()
            .Where(s => s.IsPublished)
            .OrderByDescending(s => s.PublishedAt).ThenByDescending(s => s.StoryId)
            .ToListAsync();

    public async Task<IReadOnlyList<Story>> ListAllAsync() =>
        await db.Stories.AsNoTracking()
            .OrderByDescending(s => s.CreatedAt).ThenByDescending(s => s.StoryId)
            .ToListAsync();

    public Task<Story?> FindAsync(int id) =>
        db.Stories.AsNoTracking().FirstOrDefaultAsync(s => s.StoryId == id);

    public async Task<DirectoryResult> CreateAsync(StoryFormViewModel vm)
    {
        var now = Now;
        var story = new Story { CreatedAt = now, UpdatedAt = now };
        var errors = Apply(story, vm, now);
        if (errors.Count > 0)
            return DirectoryResult.Invalid(errors);

        db.Stories.Add(story);
        await db.SaveChangesAsync();
        return DirectoryResult.Ok(story.StoryId);
    }

    public async Task<DirectoryResult> UpdateAsync(int id, StoryFormViewModel vm)
    {
        var story = await db.Stories.FirstOrDefaultAsync(s => s.StoryId == id);
        if (story is null)
            return DirectoryResult.NotFound();

        var now = Now;
        var errors = Apply(story, vm, now);
        if (errors.Count > 0)
            return DirectoryResult.Invalid(errors);

        story.UpdatedAt = now;
        await db.SaveChangesAsync();
        return DirectoryResult.Ok(id);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var story = await db.Stories.FirstOrDefaultAsync(s => s.StoryId == id);
        if (story is null)
            return false;

        db.Stories.Remove(story);
        await db.SaveChangesAsync();
        return true;
    }

    /// <summary>Validates and copies the form onto the entity. The entity is only changed when there are no errors.</summary>
    private static List<(string, string)> Apply(Story story, StoryFormViewModel vm, DateTime now)
    {
        var errors = new List<(string, string)>();
        var title = DirectoryInput.Required(vm.Title, nameof(vm.Title), "Title", errors);
        var body = DirectoryInput.Required(vm.Body, nameof(vm.Body), "Story text", errors);
        var photoKey = DirectoryInput.Optional(vm.PhotoKey);
        if (photoKey is not null && !Photos.All.Any(p => string.Equals(p.Key, photoKey, StringComparison.Ordinal)))
            errors.Add((nameof(vm.PhotoKey), "Choose one of the site's credited photos."));
        if (errors.Count > 0)
            return errors;

        story.Title = title;
        story.Body = body;
        story.PhotoKey = photoKey;
        if (!vm.IsPublished)
            story.PublishedAt = null;
        else if (!story.IsPublished || story.PublishedAt is null)
            story.PublishedAt = now;
        story.IsPublished = vm.IsPublished;
        return errors;
    }
}
