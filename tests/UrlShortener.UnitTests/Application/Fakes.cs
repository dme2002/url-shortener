using UrlShortener.Application.Abstractions;
using UrlShortener.Application.Common;
using UrlShortener.Domain.Clicks;
using UrlShortener.Domain.Codes;
using UrlShortener.Domain.ShortUrls;

namespace UrlShortener.UnitTests.Application;

internal static class TestEncoder
{
    public static readonly ShortCodeEncoder Instance = new(2_176_477_521_739, 1_234_567_890_123);
}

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

internal sealed class InMemoryClickQueue : IClickQueue
{
    public List<ClickEvent> Items { get; } = [];

    public bool TryEnqueue(ClickEvent click)
    {
        Items.Add(click);
        return true;
    }
}

/// <summary>Repositorio de clics que calcula el resumen en memoria, igual que lo haría SQL.</summary>
internal sealed class InMemoryClickRepository : IClickRepository
{
    public List<ClickEvent> Items { get; } = [];

    public Task AddRangeAsync(IReadOnlyCollection<ClickEvent> clicks, CancellationToken ct)
    {
        Items.AddRange(clicks);
        return Task.CompletedTask;
    }

    public Task<ClickSummary> GetSummaryAsync(string code, DateTime fromUtc, TimeZoneInfo timeZone, int topReferrers, CancellationToken ct)
    {
        var byCode = Items.Where(c => c.Code == code).ToList();
        var inRange = byCode.Where(c => c.ClickedAtUtc >= fromUtc).ToList();

        var summary = new ClickSummary(
            byCode.Count,
            byCode.Count == 0 ? null : byCode.Max(c => c.ClickedAtUtc),
            inRange.GroupBy(c => timeZone.LocalDate(c.ClickedAtUtc))
                .Select(g => (g.Key, g.Count()))
                .ToList(),
            inRange.GroupBy(c => c.RefererHost)
                .Select(g => (g.Key, g.Count()))
                .OrderByDescending(x => x.Item2)
                .Take(topReferrers)
                .ToList());

        return Task.FromResult(summary);
    }
}

internal sealed class InMemoryApiKeyRepository : IApiKeyRepository
{
    private readonly Dictionary<string, (long Id, byte[] Hash, bool Revoked)> _keys = new(StringComparer.OrdinalIgnoreCase);

    public IEnumerable<byte[]> Hashes => _keys.Values.Select(k => k.Hash);
    public int Lookups { get; private set; }

    public Task<long?> FindActiveIdAsync(byte[] keyHash, CancellationToken ct)
    {
        Lookups++;
        return Task.FromResult(_keys.Values
            .Where(k => !k.Revoked && k.Hash.SequenceEqual(keyHash))
            .Select(k => (long?)k.Id)
            .FirstOrDefault());
    }

    public Task<int?> TryAddAsync(string name, byte[] keyHash, DateTime createdAtUtc, CancellationToken ct) =>
        Task.FromResult<int?>(_keys.TryAdd(name, (_keys.Count + 1, keyHash, false)) ? 0 : null);

    public Task<bool> TryRevokeAsync(string name, DateTime revokedAtUtc, CancellationToken ct)
    {
        if (!_keys.TryGetValue(name, out var key) || key.Revoked)
            return Task.FromResult(false);

        _keys[name] = key with { Revoked = true };
        return Task.FromResult(true);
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
