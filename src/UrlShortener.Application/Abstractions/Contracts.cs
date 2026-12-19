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

    /// <summary>Los días de <see cref="ClickSummary.DailySinceFrom"/> son los de la zona indicada.</summary>
    Task<ClickSummary> GetSummaryAsync(string code, DateTime fromUtc, TimeZoneInfo timeZone, int topReferrers, CancellationToken ct);
}

public interface IApiKeyRepository
{
    Task<long?> FindActiveIdAsync(byte[] keyHash, CancellationToken ct);

    /// <summary>
    /// Guarda la clave. Si es la primera, le asigna los links sin dueño y devuelve cuántos fueron.
    /// Devuelve null si el nombre ya existe.
    /// </summary>
    Task<int?> TryAddAsync(string name, byte[] keyHash, DateTime createdAtUtc, CancellationToken ct);

    /// <summary>Devuelve false si no hay una clave activa con ese nombre.</summary>
    Task<bool> TryRevokeAsync(string name, DateTime revokedAtUtc, CancellationToken ct);
}

public sealed record ClickSummary(
    long TotalClicks,
    DateTime? LastClickAtUtc,
    IReadOnlyList<(DateOnly Date, int Clicks)> DailySinceFrom,
    IReadOnlyList<(string? RefererHost, int Clicks)> TopReferrers);
