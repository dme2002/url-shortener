using Microsoft.Extensions.Options;
using UrlShortener.Application.Abstractions;
using UrlShortener.Application.Common;
using UrlShortener.Application.Validation;
using UrlShortener.Domain.Codes;
using UrlShortener.Domain.ShortUrls;

namespace UrlShortener.Application.ShortUrls;

public sealed record CreateShortUrlCommand(string LongUrl, string? Alias, DateTime? ExpiresAtUtc, long ApiKeyId);

public sealed record CreateShortUrlResult(string Code, string ShortUrl, string LongUrl, DateTime? ExpiresAtUtc);

public sealed class CreateShortUrlHandler(
    IShortUrlRepository repository,
    IIdGenerator idGenerator,
    ShortCodeEncoder encoder,
    IShortUrlCache cache,
    IOptions<ShortenerOptions> options,
    TimeProvider time)
{
    // Un código generado solo puede chocar con un alias personalizado de 7 caracteres,
    // así que con pocos reintentos es más que suficiente
    private const int MaxGeneratedAttempts = 3;

    public async Task<Result<CreateShortUrlResult>> HandleAsync(CreateShortUrlCommand command, CancellationToken ct)
    {
        var opts = options.Value;

        if (UrlRules.ValidateLongUrl(command.LongUrl, opts) is { } urlError)
            return urlError;

        var now = time.GetUtcNow().UtcDateTime;
        if (command.ExpiresAtUtc is { } expiresAt && expiresAt <= now)
            return Errors.ExpirationInPast;

        var longUrl = command.LongUrl.Trim();
        ShortUrl? created = null;

        if (!string.IsNullOrWhiteSpace(command.Alias))
        {
            var alias = command.Alias.Trim();
            if (UrlRules.ValidateAlias(alias) is { } aliasError)
                return aliasError;

            var entity = ShortUrl.Create(alias, longUrl, now, command.ExpiresAtUtc, isCustomAlias: true, command.ApiKeyId);
            if (!await repository.TryAddAsync(entity, ct))
                return Errors.AliasTaken;

            created = entity;
        }
        else
        {
            for (var attempt = 0; attempt < MaxGeneratedAttempts && created is null; attempt++)
            {
                var id = await idGenerator.NextAsync(ct);
                var code = encoder.Encode(id);
                var entity = ShortUrl.Create(code, longUrl, now, command.ExpiresAtUtc, isCustomAlias: false, command.ApiKeyId);

                if (await repository.TryAddAsync(entity, ct))
                    created = entity;
            }

            if (created is null)
                throw new InvalidOperationException("No se pudo generar un código único después de varios intentos.");
        }

        // Pre-calentamos la caché: lo normal es que el link se visite justo después de crearlo
        await cache.SetAsync(created, ct);

        return new CreateShortUrlResult(
            created.Code,
            $"{opts.BaseUrl.TrimEnd('/')}/{created.Code}",
            created.LongUrl,
            created.ExpiresAtUtc);
    }
}
