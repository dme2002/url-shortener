using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UrlShortener.Application.Abstractions;
using UrlShortener.Application.Common;
using UrlShortener.Domain.ShortUrls;

namespace UrlShortener.Infrastructure.Caching;

/// <summary>
/// Si Redis falla, se registra el error y se sigue contra la base de datos.
/// La caché acelera pero nunca debe tumbar una redirección.
/// </summary>
internal sealed class RedisShortUrlCache(
    IDistributedCache cache,
    IOptions<ShortenerOptions> options,
    TimeProvider time,
    ILogger<RedisShortUrlCache> logger) : IShortUrlCache
{
    private static string Key(string code) => $"url:{code}";

    public async Task<CachedShortUrl?> GetAsync(string code, CancellationToken ct)
    {
        try
        {
            var bytes = await cache.GetAsync(Key(code), ct);
            return bytes is null ? null : JsonSerializer.Deserialize<CachedShortUrl>(bytes);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Fallo leyendo {Code} de Redis, se usará la base de datos", code);
            return null;
        }
    }

    public async Task SetAsync(ShortUrl shortUrl, CancellationToken ct)
    {
        var ttl = TimeSpan.FromMinutes(options.Value.CacheTtlMinutes);

        // Si el link expira antes que el TTL, la caché no debe sobrevivirle
        if (shortUrl.ExpiresAtUtc is { } expiresAt)
        {
            var remaining = expiresAt - time.GetUtcNow().UtcDateTime;
            if (remaining <= TimeSpan.Zero)
                return;

            if (remaining < ttl)
                ttl = remaining;
        }

        try
        {
            var payload = JsonSerializer.SerializeToUtf8Bytes(
                new CachedShortUrl(shortUrl.LongUrl, shortUrl.ExpiresAtUtc));

            await cache.SetAsync(
                Key(shortUrl.Code),
                payload,
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = ttl },
                ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Fallo escribiendo {Code} en Redis", shortUrl.Code);
        }
    }
}
