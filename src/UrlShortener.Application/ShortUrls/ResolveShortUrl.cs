using UrlShortener.Application.Abstractions;
using UrlShortener.Application.Common;
using UrlShortener.Application.Validation;
using UrlShortener.Domain.Clicks;

namespace UrlShortener.Application.ShortUrls;

/// <summary>Datos de la petición HTTP que interesan para las estadísticas.</summary>
public sealed record ClickMetadata(string? Referer, string? UserAgent);

public sealed class ResolveShortUrlHandler(
    IShortUrlRepository repository,
    IShortUrlCache cache,
    IClickQueue clickQueue,
    TimeProvider time)
{
    public async Task<Result<string>> HandleAsync(string code, ClickMetadata? click, CancellationToken ct)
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

            Track(code, click, now);
            return cached.LongUrl;
        }

        // 2. Cache miss: base de datos y luego llenamos la caché (cache-aside)
        var shortUrl = await repository.GetByCodeAsync(code, ct);
        if (shortUrl is null)
            return Errors.LinkNotFound;

        if (shortUrl.IsExpired(now))
            return Errors.LinkExpired;

        await cache.SetAsync(shortUrl, ct);
        Track(code, click, now);
        return shortUrl.LongUrl;
    }

    // Solo se encola: escribir en la base ocurre después, en segundo plano.
    // Así registrar un clic no le suma latencia a la redirección.
    private void Track(string code, ClickMetadata? click, DateTime now)
    {
        if (click is null)
            return;

        clickQueue.TryEnqueue(ClickEvent.Create(code, now, click.Referer, click.UserAgent));
    }
}
