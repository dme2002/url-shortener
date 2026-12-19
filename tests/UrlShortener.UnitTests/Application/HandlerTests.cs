using Microsoft.Extensions.Options;
using UrlShortener.Application.Abstractions;
using UrlShortener.Application.Common;
using UrlShortener.Application.ShortUrls;
using UrlShortener.Domain.Clicks;
using UrlShortener.Domain.ShortUrls;

namespace UrlShortener.UnitTests.Application;

public class CreateShortUrlHandlerTests
{
    private const long ApiKeyId = 7;
    private readonly InMemoryRepository _repo = new();
    private readonly InMemoryCache _cache = new();
    private readonly FixedTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));

    private CreateShortUrlHandler CreateHandler(long firstId = 1) => new(
        _repo,
        new SequentialIdGenerator(firstId),
        TestEncoder.Instance,
        _cache,
        Options.Create(new ShortenerOptions { BaseUrl = "https://sho.rt/" }),
        _time);

    [Fact]
    public async Task Genera_codigo_de_7_caracteres_y_lo_guarda()
    {
        var result = await CreateHandler().HandleAsync(new("https://example.com", null, null, ApiKeyId), default);

        Assert.True(result.IsSuccess);
        Assert.Equal(TestEncoder.Instance.Encode(1), result.Value.Code);
        Assert.Equal($"https://sho.rt/{result.Value.Code}", result.Value.ShortUrl);
        Assert.True(_repo.Items.ContainsKey(result.Value.Code));
        Assert.True(_cache.Items.ContainsKey(result.Value.Code));
        Assert.Equal(ApiKeyId, _repo.Items[result.Value.Code].ApiKeyId);
    }

    [Fact]
    public async Task Usa_el_alias_cuando_viene()
    {
        var result = await CreateHandler().HandleAsync(new("https://example.com", "promo", null, ApiKeyId), default);

        Assert.True(result.IsSuccess);
        Assert.Equal("promo", result.Value.Code);
        Assert.True(_repo.Items["promo"].IsCustomAlias);
        Assert.Equal(ApiKeyId, _repo.Items["promo"].ApiKeyId);
    }

    [Fact]
    public async Task Alias_repetido_devuelve_conflicto()
    {
        var handler = CreateHandler();
        await handler.HandleAsync(new("https://example.com", "promo", null, ApiKeyId), default);

        var result = await handler.HandleAsync(new("https://otro.com", "promo", null, ApiKeyId), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(Errors.AliasTaken, result.Error);
    }

    [Fact]
    public async Task Reintenta_si_el_codigo_generado_choca_con_un_alias()
    {
        // Alguien registró como alias justo el código que tocaría al id 1
        var takenCode = TestEncoder.Instance.Encode(1);
        _repo.Items[takenCode] = ShortUrl.Create(takenCode, "https://x.com", _time.Now.UtcDateTime, null, true);

        var result = await CreateHandler().HandleAsync(new("https://example.com", null, null, ApiKeyId), default);

        Assert.True(result.IsSuccess);
        Assert.Equal(TestEncoder.Instance.Encode(2), result.Value.Code);
    }

    [Fact]
    public async Task Rechaza_expiracion_en_el_pasado()
    {
        var past = _time.Now.UtcDateTime.AddMinutes(-1);
        var result = await CreateHandler().HandleAsync(new("https://example.com", null, past, ApiKeyId), default);

        Assert.Equal(Errors.ExpirationInPast, result.Error);
        Assert.Empty(_repo.Items);
    }
}

public class ResolveShortUrlHandlerTests
{
    private readonly InMemoryRepository _repo = new();
    private readonly InMemoryCache _cache = new();
    private readonly InMemoryClickQueue _clicks = new();
    private readonly FixedTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));
    private static readonly ClickMetadata Browser = new("https://www.facebook.com/some/post?id=123", "Mozilla/5.0");

    private ResolveShortUrlHandler CreateHandler() => new(_repo, _cache, _clicks, _time);

    [Fact]
    public async Task Cache_hit_no_toca_la_base()
    {
        _cache.Items["abc1234"] = new CachedShortUrl("https://example.com", null);

        var result = await CreateHandler().HandleAsync("abc1234", Browser, default);

        Assert.Equal("https://example.com", result.Value);
        Assert.Equal(0, _repo.Reads);
    }

    [Fact]
    public async Task Cache_miss_lee_la_base_y_llena_la_cache()
    {
        _repo.Items["abc1234"] = ShortUrl.Create("abc1234", "https://example.com", _time.Now.UtcDateTime, null, false);

        var result = await CreateHandler().HandleAsync("abc1234", Browser, default);

        Assert.Equal("https://example.com", result.Value);
        Assert.True(_cache.Items.ContainsKey("abc1234"));
    }

    [Fact]
    public async Task Link_expirado_devuelve_gone()
    {
        var created = _time.Now.UtcDateTime;
        _repo.Items["abc1234"] = ShortUrl.Create("abc1234", "https://example.com", created, created.AddHours(1), false);
        _time.Now = _time.Now.AddHours(2);

        var result = await CreateHandler().HandleAsync("abc1234", Browser, default);

        Assert.Equal(Errors.LinkExpired, result.Error);
    }

    [Theory]
    [InlineData("noexiste")]
    [InlineData("x")]
    [InlineData("../../etc")]
    public async Task Codigo_inexistente_o_mal_formado_devuelve_not_found(string code)
    {
        var result = await CreateHandler().HandleAsync(code, Browser, default);
        Assert.Equal(Errors.LinkNotFound, result.Error);
    }

    [Fact]
    public async Task Los_codigos_distinguen_mayusculas()
    {
        _repo.Items["AbC1234"] = ShortUrl.Create("AbC1234", "https://example.com", _time.Now.UtcDateTime, null, false);

        var result = await CreateHandler().HandleAsync("abc1234", Browser, default);

        Assert.Equal(Errors.LinkNotFound, result.Error);
    }

    [Fact]
    public async Task Redireccion_exitosa_encola_un_clic_desde_cache_y_desde_base()
    {
        _cache.Items["encache"] = new CachedShortUrl("https://a.com", null);
        _repo.Items["enbase1"] = ShortUrl.Create("enbase1", "https://b.com", _time.Now.UtcDateTime, null, false);

        var handler = CreateHandler();
        await handler.HandleAsync("encache", Browser, default);
        await handler.HandleAsync("enbase1", Browser, default);

        Assert.Equal(new[] { "encache", "enbase1" }, _clicks.Items.Select(c => c.Code));
        Assert.All(_clicks.Items, c => Assert.Equal("www.facebook.com", c.RefererHost));
    }

    [Fact]
    public async Task No_registra_clics_de_links_inexistentes_o_expirados()
    {
        var created = _time.Now.UtcDateTime;
        _repo.Items["vencido"] = ShortUrl.Create("vencido", "https://example.com", created, created.AddMinutes(1), false);
        _time.Now = _time.Now.AddMinutes(5);

        var handler = CreateHandler();
        await handler.HandleAsync("noexiste", Browser, default);
        await handler.HandleAsync("vencido", Browser, default);

        Assert.Empty(_clicks.Items);
    }
}

public class GetShortUrlStatsHandlerTests
{
    private const long ApiKeyId = 7;
    private readonly InMemoryRepository _repo = new();
    private readonly InMemoryClickRepository _clicks = new();
    private readonly FixedTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 15, 0, 0, TimeSpan.Zero));

    private GetShortUrlStatsHandler CreateHandler() => new(_repo, _clicks, _time);

    private void SeedLink(string code = "abc1234") =>
        _repo.Items[code] = ShortUrl.Create(code, "https://example.com", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), null, false, ApiKeyId);

    private void SeedClick(DateTime atUtc, string? referer = null, string code = "abc1234") =>
        _clicks.Items.Add(ClickEvent.Create(code, atUtc, referer, "Mozilla/5.0"));

    [Fact]
    public async Task Link_inexistente_devuelve_not_found()
    {
        var result = await CreateHandler().HandleAsync("noexiste", null, null, ApiKeyId, default);
        Assert.Equal(Errors.LinkNotFound, result.Error);
    }

    [Theory]
    [InlineData(99L)]
    [InlineData(null)]
    public async Task Link_de_otra_clave_o_sin_propietario_devuelve_not_found(long? owner)
    {
        _repo.Items["ajeno12"] = ShortUrl.Create("ajeno12", "https://example.com", _time.Now.UtcDateTime, null, false, owner);

        var result = await CreateHandler().HandleAsync("ajeno12", null, null, ApiKeyId, default);

        Assert.Equal(Errors.LinkNotFound, result.Error);
    }

    [Fact]
    public async Task Link_sin_clics_devuelve_ceros_y_todos_los_dias()
    {
        SeedLink();

        var stats = (await CreateHandler().HandleAsync("abc1234", 7, null, ApiKeyId, default)).Value;

        Assert.Equal(0, stats.TotalClicks);
        Assert.Null(stats.LastClickAtUtc);
        Assert.Equal(7, stats.Daily.Count);
        Assert.All(stats.Daily, d => Assert.Equal(0, d.Clicks));
        Assert.Equal(new DateOnly(2026, 12, 12), stats.Daily[0].Date);
        Assert.Equal(new DateOnly(2026, 12, 18), stats.Daily[^1].Date);
        Assert.Empty(stats.TopReferrers);
    }

    [Fact]
    public async Task Agrupa_por_dia_y_por_referer()
    {
        SeedLink();
        var today = new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc);
        SeedClick(today, "https://www.facebook.com/x");
        SeedClick(today.AddHours(1), "https://m.facebook.com/y");
        SeedClick(today.AddHours(2), "https://www.facebook.com/z");
        SeedClick(today.AddDays(-1));
        SeedClick(today, code: "otro123");

        var stats = (await CreateHandler().HandleAsync("abc1234", 7, null, ApiKeyId, default)).Value;

        Assert.Equal(4, stats.TotalClicks);
        Assert.Equal(today.AddHours(2), stats.LastClickAtUtc);
        Assert.Equal(3, stats.Daily[^1].Clicks);
        Assert.Equal(1, stats.Daily[^2].Clicks);
        Assert.Equal(new ReferrerClicks("www.facebook.com", 2), stats.TopReferrers[0]);
        Assert.Contains(new ReferrerClicks("(directo)", 1), stats.TopReferrers);
    }

    [Fact]
    public async Task Las_fechas_se_devuelven_marcadas_como_utc()
    {
        // SQL Server devuelve datetime2 con Kind Unspecified, y así el JSON saldría sin la "Z"
        var fromSql = new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Unspecified);
        _repo.Items["abc1234"] = ShortUrl.Create("abc1234", "https://example.com", fromSql, fromSql.AddDays(1), false, ApiKeyId);
        SeedClick(fromSql);

        var stats = (await CreateHandler().HandleAsync("abc1234", 7, null, ApiKeyId, default)).Value;

        Assert.Equal(DateTimeKind.Utc, stats.CreatedAtUtc.Kind);
        Assert.Equal(DateTimeKind.Utc, stats.ExpiresAtUtc!.Value.Kind);
        Assert.Equal(DateTimeKind.Utc, stats.LastClickAtUtc!.Value.Kind);
        Assert.Equal(fromSql, stats.LastClickAtUtc);
    }

    [Fact]
    public async Task Los_dias_se_agrupan_en_la_zona_pedida()
    {
        // 19 de diciembre 05:25 UTC son las 23:25 del 18 en Honduras
        _time.Now = new DateTimeOffset(2026, 12, 19, 5, 30, 0, TimeSpan.Zero);
        SeedLink();
        SeedClick(new DateTime(2026, 12, 19, 5, 25, 0, DateTimeKind.Utc));

        var utc = (await CreateHandler().HandleAsync("abc1234", 2, null, ApiKeyId, default)).Value;
        var honduras = (await CreateHandler().HandleAsync("abc1234", 2, "America/Tegucigalpa", ApiKeyId, default)).Value;

        Assert.Equal("UTC", utc.TimeZone);
        Assert.Equal(new DailyClicks(new DateOnly(2026, 12, 19), 1), utc.Daily[^1]);
        Assert.Equal("America/Tegucigalpa", honduras.TimeZone);
        Assert.Equal(new DailyClicks(new DateOnly(2026, 12, 18), 1), honduras.Daily[^1]);
        Assert.Equal(utc.LastClickAtUtc, honduras.LastClickAtUtc);
    }

    [Fact]
    public async Task Zona_desconocida_devuelve_error()
    {
        SeedLink();
        var result = await CreateHandler().HandleAsync("abc1234", 7, "Marte/Olimpo", ApiKeyId, default);
        Assert.Equal(Errors.TimeZoneInvalid, result.Error);
    }

    [Fact]
    public async Task Clics_fuera_del_rango_cuentan_en_el_total_pero_no_en_la_grafica()
    {
        SeedLink();
        SeedClick(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));

        var stats = (await CreateHandler().HandleAsync("abc1234", 7, null, ApiKeyId, default)).Value;

        Assert.Equal(1, stats.TotalClicks);
        Assert.Equal(0, stats.Daily.Sum(d => d.Clicks));
    }

    [Theory]
    [InlineData(null, 30)]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(1000, 365)]
    public async Task El_rango_de_dias_se_limita(int? requested, int expected)
    {
        SeedLink();
        var stats = (await CreateHandler().HandleAsync("abc1234", requested, null, ApiKeyId, default)).Value;
        Assert.Equal(expected, stats.Days);
        Assert.Equal(expected, stats.Daily.Count);
    }
}
