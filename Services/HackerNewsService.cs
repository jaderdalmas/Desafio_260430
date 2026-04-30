using System.Text.Json;
using System.Text.Json.Serialization;
using HackerNewsApi.Models;
using Microsoft.Extensions.Caching.Memory;

namespace HackerNewsApi.Services;

public class HackerNewsService : IHackerNewsService
{
    private const string BestStoriesUrl = "https://hacker-news.firebaseio.com/v0/beststories.json";
    private const string ItemUrl = "https://hacker-news.firebaseio.com/v0/item/{0}.json";
    private const string BestStoriesCacheKey = "best_story_ids";
    private const string ItemCacheKeyPrefix = "item_";

    private static readonly TimeSpan BestStoriesCacheDuration = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan ItemCacheDuration = TimeSpan.FromMinutes(10);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    private readonly HttpClient _httpClient;
    private readonly IMemoryCache _cache;
    private readonly ILogger<HackerNewsService> _logger;

    // Semaphore limits concurrent outbound requests to the HN API so we don't
    // hammer it when many callers arrive simultaneously.
    private readonly SemaphoreSlim _semaphore = new(20, 20);

    public HackerNewsService(HttpClient httpClient, IMemoryCache cache, ILogger<HackerNewsService> logger)
    {
        _httpClient = httpClient;
        _cache = cache;
        _logger = logger;
    }

    public async Task<IEnumerable<Story>> GetBestStoriesAsync(int count, CancellationToken cancellationToken = default)
    {
        var ids = await GetBestStoryIdsAsync(cancellationToken);

        // Only fetch the top `count` IDs — no need to retrieve every story.
        var topIds = ids.Take(count).ToArray();

        var stories = await Task.WhenAll(topIds.Select(id => GetStoryAsync(id, cancellationToken)));

        return stories
            .OfType<Story>()
            .OrderByDescending(s => s.Score);
    }

    private async Task<int[]> GetBestStoryIdsAsync(CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(BestStoriesCacheKey, out int[]? cached) && cached is not null)
            return cached;

        var json = await _httpClient.GetStringAsync(BestStoriesUrl, cancellationToken);
        var ids = JsonSerializer.Deserialize<int[]>(json, JsonOptions) ?? [];

        _cache.Set(BestStoriesCacheKey, ids, BestStoriesCacheDuration);
        return ids;
    }

    private async Task<Story?> GetStoryAsync(int id, CancellationToken cancellationToken)
    {
        var cacheKey = $"{ItemCacheKeyPrefix}{id}";

        if (_cache.TryGetValue(cacheKey, out Story? cached))
            return cached;

        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            // Double-check after acquiring the semaphore — another concurrent
            // request may have already populated the cache entry.
            if (_cache.TryGetValue(cacheKey, out cached))
                return cached;

            var url = string.Format(ItemUrl, id);
            var json = await _httpClient.GetStringAsync(url, cancellationToken);
            var item = JsonSerializer.Deserialize<HackerNewsItem>(json, JsonOptions);

            if (item is null)
                return null;

            var story = MapToStory(item);
            _cache.Set(cacheKey, story, ItemCacheDuration);
            return story;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch story {Id}", id);
            return null;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private static Story MapToStory(HackerNewsItem item) => new()
    {
        Title = item.Title ?? string.Empty,
        Uri = item.Url,
        PostedBy = item.By,
        Time = DateTimeOffset.FromUnixTimeSeconds(item.Time),
        Score = item.Score,
        CommentCount = item.Kids?.Length ?? 0,
    };
}
