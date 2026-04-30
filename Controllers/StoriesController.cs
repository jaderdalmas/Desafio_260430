using HackerNewsApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace HackerNewsApi.Controllers;

[ApiController]
[Route("[controller]")]
public class StoriesController : ControllerBase
{
    private readonly IHackerNewsService _hackerNewsService;

    public StoriesController(IHackerNewsService hackerNewsService)
    {
        _hackerNewsService = hackerNewsService;
    }

    /// <summary>
    /// Returns the best <paramref name="n"/> Hacker News stories ordered by score descending.
    /// </summary>
    [HttpGet("best/{n:int}")]
    public async Task<IActionResult> GetBestStories(
        [FromRoute] int n,
        CancellationToken cancellationToken)
    {
        if (n <= 0)
            return BadRequest("n must be a positive integer.");

        var stories = await _hackerNewsService.GetBestStoriesAsync(n, cancellationToken);
        return Ok(stories);
    }
}
