using UrlShortener.Application.Abstractions;
using UrlShortener.Domain.ShortUrls;

namespace UrlShortener.UnitTests.Application;

internal sealed class InMemoryRepository : IShortUrlRepository
{
    public Dictionary<string, ShortUrl> Items { get; } = new(StringComparer.Ordinal);
    public int Reads { get; private set; }

    public Task<ShortUrl?> GetByCodeAsync(string code, CancellationToken ct)
    {
        Reads++;
        return Task.FromResult(Items.GetValueOrDefault(code));
    }

    public Task<bool> TryAddAsync(ShortUrl shortUrl, CancellationToken ct) =>
        Task.FromResult(Items.TryAdd(shortUrl.Code, shortUrl));
}

internal sealed class InMemoryCache : IShortUrlCache
{
    public Dictionary<string, CachedShortUrl> Items { get; } = new(StringComparer.Ordinal);

    public Task<CachedShortUrl?> GetAsync(string code, CancellationToken ct) =>
        Task.FromResult(Items.GetValueOrDefault(code));

    public Task SetAsync(ShortUrl shortUrl, CancellationToken ct)
    {
        Items[shortUrl.Code] = new CachedShortUrl(shortUrl.LongUrl, shortUrl.ExpiresAtUtc);
        return Task.CompletedTask;
    }
}

internal sealed class SequentialIdGenerator(long start = 1) : IIdGenerator
{
    private long _next = start;
    public ValueTask<long> NextAsync(CancellationToken ct) => ValueTask.FromResult(_next++);
}

internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
}
