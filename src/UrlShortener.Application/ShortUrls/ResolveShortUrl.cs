using UrlShortener.Application.Abstractions;
using UrlShortener.Application.Common;
using UrlShortener.Application.Validation;

namespace UrlShortener.Application.ShortUrls;

public sealed class ResolveShortUrlHandler(
    IShortUrlRepository repository,
    IShortUrlCache cache,
    TimeProvider time)
{
    public async Task<Result<string>> HandleAsync(string code, CancellationToken ct)
    {
        // Filtra basura antes de tocar Redis o SQL
        if (!UrlRules.IsWellFormedCode(code))
            return Errors.LinkNotFound;

        var now = time.GetUtcNow().UtcDateTime;

        // 1. Camino caliente: Redis
        var cached = await cache.GetAsync(code, ct);
        if (cached is not null)
        {
            if (cached.ExpiresAtUtc is { } cachedExpiry && cachedExpiry <= now)
                return Errors.LinkExpired;

            return cached.LongUrl;
        }

        // 2. Cache miss: base de datos y luego llenamos la caché (cache-aside)
        var shortUrl = await repository.GetByCodeAsync(code, ct);
        if (shortUrl is null)
            return Errors.LinkNotFound;

        if (shortUrl.IsExpired(now))
            return Errors.LinkExpired;

        await cache.SetAsync(shortUrl, ct);
        return shortUrl.LongUrl;
    }
}
