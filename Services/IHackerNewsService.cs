using HackerNewsApi.Models;

namespace HackerNewsApi.Services;

public interface IHackerNewsService
{
    Task<IEnumerable<Story>> GetBestStoriesAsync(int count, CancellationToken cancellationToken = default);
}
