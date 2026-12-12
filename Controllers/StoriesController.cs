using Dugtong.Services;
using Dugtong.ViewModels.Directory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dugtong.Controllers;

/// <summary>Public list of published stories.</summary>
[AllowAnonymous]
public class StoriesController(IStoryService stories) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(new StoryListViewModel { Stories = await stories.ListPublishedAsync() });
    }
}
