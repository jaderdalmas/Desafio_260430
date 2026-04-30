# Hacker News Best Stories API

A RESTful ASP.NET Core API that returns the top N stories from the [Hacker News API](https://github.com/HackerNews/API), ranked by score in descending order.

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download)

## Running the application

```bash
dotnet run
```

The API starts on `http://localhost:5000` (and `https://localhost:5001` if HTTPS is configured).

## Endpoint

```
GET /stories/best/{n}
```

Returns the best `n` stories from Hacker News sorted by score descending.

**Example request:**

```
GET /stories/best/10
```

**Example response:**

```json
[
  {
    "title": "A uBlock Origin update was rejected from the Chrome Web Store",
    "uri": "https://github.com/uBlockOrigin/uBlock-issues/issues/745",
    "postedBy": "ismaildonmez",
    "time": "2019-10-12T13:43:01+00:00",
    "score": 1716,
    "commentCount": 572
  },
  ...
]
```

**Error responses:**

- `400 Bad Request` — when `n` is not a positive integer.

## Assumptions

- **Comment count** is derived from the `kids` array length on each HN item. The Hacker News API does not expose a direct comment count field; `kids` lists immediate child comment IDs, which matches the count shown on the HN website.
- **Best stories list** is taken as-is from the HN `/beststories.json` endpoint, which already returns up to 500 IDs pre-ranked by HN. We take only the first `n` IDs from that list before fetching details, avoiding redundant network calls.
- The `uri` field can be `null` for Ask HN / Show HN posts that have no external URL.
- `n` values larger than 500 are silently capped by the upstream HN best-stories list (which contains at most 500 IDs).

## Design for efficiency

### In-memory caching

Two cache layers prevent redundant calls to the Hacker News API:

| Cache entry | TTL | Rationale |
|---|---|---|
| Best story IDs list | 5 minutes | The list changes infrequently; a short TTL keeps results reasonably fresh. |
| Individual story items | 10 minutes | Story metadata (score, comments) changes slowly; longer TTL reduces per-item fetches. |

### Parallel fetching with concurrency limit

Story details are fetched in parallel via `Task.WhenAll`. A `SemaphoreSlim(20)` caps simultaneous outbound requests at 20 so that a large `n` (e.g. 500) does not flood the upstream API with hundreds of concurrent connections.

### Typed `HttpClient` via `IHttpClientFactory`

Using `AddHttpClient<T>` registers a `HttpClient` managed by `IHttpClientFactory`, which handles connection pooling and socket exhaustion correctly.

## Enhancements given more time

- **Distributed cache (Redis)** — swap `IMemoryCache` for `IDistributedCache` backed by Redis so multiple API instances share the same cache, improving hit rates in horizontally scaled deployments.
- **Background refresh** — pre-emptively refresh the best-story-IDs cache just before it expires (stale-while-revalidate pattern) to eliminate the occasional slow response when the cache is cold.
- **Rate limiting** — add ASP.NET Core rate limiting middleware (e.g. fixed-window per IP) to protect the service itself under high client load.
- **Resilience policies** — wrap outbound HTTP calls with Polly retry / circuit-breaker policies via `Microsoft.Extensions.Http.Resilience` to gracefully handle transient HN API failures.
- **OpenAPI / Swagger** — expose a `/swagger` UI for interactive exploration.
- **Structured logging / observability** — emit structured logs and metrics (e.g. cache hit ratio, upstream latency) via OpenTelemetry.
- **Integration tests** — add tests with a mock `HttpMessageHandler` to verify mapping, sorting, and caching logic without hitting the real HN API.
