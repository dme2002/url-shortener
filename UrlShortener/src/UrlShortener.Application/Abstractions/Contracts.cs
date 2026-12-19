using UrlShortener.Domain.ShortUrls;

namespace UrlShortener.Application.Abstractions;

public interface IShortUrlRepository
{
    Task<ShortUrl?> GetByCodeAsync(string code, CancellationToken ct);

    /// <summary>Devuelve false si el código ya existe, en vez de lanzar excepción.</summary>
    Task<bool> TryAddAsync(ShortUrl shortUrl, CancellationToken ct);
}

public interface IShortUrlCache
{
    Task<CachedShortUrl?> GetAsync(string code, CancellationToken ct);
    Task SetAsync(ShortUrl shortUrl, CancellationToken ct);
}

public sealed record CachedShortUrl(string LongUrl, DateTime? ExpiresAtUtc);

public interface IIdGenerator
{
    ValueTask<long> NextAsync(CancellationToken ct);
}
