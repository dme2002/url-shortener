using UrlShortener.Application.Abstractions;
using UrlShortener.Application.Common;
using UrlShortener.Application.Validation;

namespace UrlShortener.Application.ShortUrls;

public sealed record DailyClicks(DateOnly Date, int Clicks);

public sealed record ReferrerClicks(string Referrer, int Clicks);

public sealed record ShortUrlStats(
    string Code,
    string LongUrl,
    DateTime CreatedAtUtc,
    DateTime? ExpiresAtUtc,
    long TotalClicks,
    DateTime? LastClickAtUtc,
    int Days,
    string TimeZone,
    IReadOnlyList<DailyClicks> Daily,
    IReadOnlyList<ReferrerClicks> TopReferrers);

public sealed class GetShortUrlStatsHandler(
    IShortUrlRepository repository,
    IClickRepository clicks,
    TimeProvider time)
{
    public const int DefaultDays = 30;
    public const int MaxDays = 365;
    private const int TopReferrers = 10;
    private const string DirectTraffic = "(directo)";

    public async Task<Result<ShortUrlStats>> HandleAsync(string code, int? days, string? timeZone, long apiKeyId, CancellationToken ct)
    {
        if (TimeZones.Find(timeZone) is not { } zone)
            return Errors.TimeZoneInvalid;

        if (!UrlRules.IsWellFormedCode(code))
            return Errors.LinkNotFound;

        var shortUrl = await repository.GetByCodeAsync(code, ct);

        // Un link ajeno responde igual que uno inexistente
        if (shortUrl is null || shortUrl.ApiKeyId != apiKeyId)
            return Errors.LinkNotFound;

        var range = Math.Clamp(days ?? DefaultDays, 1, MaxDays);

        // Los días son los de la zona pedida (UTC si no se indica). "Hoy" cuenta como uno de los días del rango.
        var today = zone.LocalDate(time.GetUtcNow().UtcDateTime);
        var firstDay = today.AddDays(-(range - 1));
        var fromUtc = zone.StartOfDayUtc(firstDay);

        var summary = await clicks.GetSummaryAsync(code, fromUtc, zone, TopReferrers, ct);

        // Rellenamos con ceros los días sin clics para que el frontend pueda graficar directo
        var byDay = summary.DailySinceFrom.ToDictionary(d => d.Date, d => d.Clicks);
        var daily = Enumerable.Range(0, range)
            .Select(i => firstDay.AddDays(i))
            .Select(d => new DailyClicks(d, byDay.GetValueOrDefault(d)))
            .ToList();

        var referrers = summary.TopReferrers
            .Select(r => new ReferrerClicks(r.RefererHost ?? DirectTraffic, r.Clicks))
            .ToList();

        return new ShortUrlStats(
            shortUrl.Code,
            shortUrl.LongUrl,
            AsUtc(shortUrl.CreatedAtUtc),
            AsUtc(shortUrl.ExpiresAtUtc),
            summary.TotalClicks,
            AsUtc(summary.LastClickAtUtc),
            range,
            zone.Id,
            daily,
            referrers);
    }

    // datetime2 no guarda la zona: sin esto el JSON sale sin "Z" y el navegador lo lee como hora local
    private static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static DateTime? AsUtc(DateTime? value) => value is { } v ? AsUtc(v) : null;
}
