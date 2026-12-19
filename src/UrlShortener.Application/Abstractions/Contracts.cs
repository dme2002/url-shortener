using UrlShortener.Domain.Clicks;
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

/// <summary>
/// Cola en memoria para registrar clics sin frenar la redirección.
/// Es síncrona y nunca bloquea: si la cola está llena, el clic se descarta.
/// </summary>
public interface IClickQueue
{
    bool TryEnqueue(ClickEvent click);
}

public interface IClickRepository
{
    Task AddRangeAsync(IReadOnlyCollection<ClickEvent> clicks, CancellationToken ct);
    Task<ClickSummary> GetSummaryAsync(string code, DateTime fromUtc, int topReferrers, CancellationToken ct);
}

public sealed record ClickSummary(
    long TotalClicks,
    DateTime? LastClickAtUtc,
    IReadOnlyList<(DateOnly Date, int Clicks)> DailySinceFrom,
    IReadOnlyList<(string? RefererHost, int Clicks)> TopReferrers);
