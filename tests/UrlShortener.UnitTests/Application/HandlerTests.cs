using Microsoft.Extensions.Options;
using UrlShortener.Application.Common;
using UrlShortener.Application.ShortUrls;
using UrlShortener.Domain.Codes;
using UrlShortener.Domain.ShortUrls;
using UrlShortener.Application.Abstractions;

namespace UrlShortener.UnitTests.Application;

public class CreateShortUrlHandlerTests
{
    private readonly InMemoryRepository _repo = new();
    private readonly InMemoryCache _cache = new();
    private readonly FixedTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));

    private CreateShortUrlHandler CreateHandler(long firstId = 1) => new(
        _repo,
        new SequentialIdGenerator(firstId),
        _cache,
        Options.Create(new ShortenerOptions { BaseUrl = "https://sho.rt/" }),
        _time);

    [Fact]
    public async Task Genera_codigo_de_7_caracteres_y_lo_guarda()
    {
        var result = await CreateHandler().HandleAsync(new("https://example.com", null, null), default);

        Assert.True(result.IsSuccess);
        Assert.Equal(ShortCodeEncoder.Encode(1), result.Value.Code);
        Assert.Equal($"https://sho.rt/{result.Value.Code}", result.Value.ShortUrl);
        Assert.True(_repo.Items.ContainsKey(result.Value.Code));
        Assert.True(_cache.Items.ContainsKey(result.Value.Code));
    }

    [Fact]
    public async Task Usa_el_alias_cuando_viene()
    {
        var result = await CreateHandler().HandleAsync(new("https://example.com", "promo", null), default);

        Assert.True(result.IsSuccess);
        Assert.Equal("promo", result.Value.Code);
        Assert.True(_repo.Items["promo"].IsCustomAlias);
    }

    [Fact]
    public async Task Alias_repetido_devuelve_conflicto()
    {
        var handler = CreateHandler();
        await handler.HandleAsync(new("https://example.com", "promo", null), default);

        var result = await handler.HandleAsync(new("https://otro.com", "promo", null), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(Errors.AliasTaken, result.Error);
    }

    [Fact]
    public async Task Reintenta_si_el_codigo_generado_choca_con_un_alias()
    {
        // Alguien registró como alias justo el código que tocaría al id 1
        var takenCode = ShortCodeEncoder.Encode(1);
        _repo.Items[takenCode] = ShortUrl.Create(takenCode, "https://x.com", _time.Now.UtcDateTime, null, true);

        var result = await CreateHandler().HandleAsync(new("https://example.com", null, null), default);

        Assert.True(result.IsSuccess);
        Assert.Equal(ShortCodeEncoder.Encode(2), result.Value.Code);
    }

    [Fact]
    public async Task Rechaza_expiracion_en_el_pasado()
    {
        var past = _time.Now.UtcDateTime.AddMinutes(-1);
        var result = await CreateHandler().HandleAsync(new("https://example.com", null, past), default);

        Assert.Equal(Errors.ExpirationInPast, result.Error);
        Assert.Empty(_repo.Items);
    }
}

public class ResolveShortUrlHandlerTests
{
    private readonly InMemoryRepository _repo = new();
    private readonly InMemoryCache _cache = new();
    private readonly FixedTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));

    private ResolveShortUrlHandler CreateHandler() => new(_repo, _cache, _time);

    [Fact]
    public async Task Cache_hit_no_toca_la_base()
    {
        _cache.Items["abc1234"] = new CachedShortUrl("https://example.com", null);

        var result = await CreateHandler().HandleAsync("abc1234", default);

        Assert.Equal("https://example.com", result.Value);
        Assert.Equal(0, _repo.Reads);
    }

    [Fact]
    public async Task Cache_miss_lee_la_base_y_llena_la_cache()
    {
        _repo.Items["abc1234"] = ShortUrl.Create("abc1234", "https://example.com", _time.Now.UtcDateTime, null, false);

        var result = await CreateHandler().HandleAsync("abc1234", default);

        Assert.Equal("https://example.com", result.Value);
        Assert.True(_cache.Items.ContainsKey("abc1234"));
    }

    [Fact]
    public async Task Link_expirado_devuelve_gone()
    {
        var created = _time.Now.UtcDateTime;
        _repo.Items["abc1234"] = ShortUrl.Create("abc1234", "https://example.com", created, created.AddHours(1), false);
        _time.Now = _time.Now.AddHours(2);

        var result = await CreateHandler().HandleAsync("abc1234", default);

        Assert.Equal(Errors.LinkExpired, result.Error);
    }

    [Theory]
    [InlineData("noexiste")]
    [InlineData("x")]
    [InlineData("../../etc")]
    public async Task Codigo_inexistente_o_mal_formado_devuelve_not_found(string code)
    {
        var result = await CreateHandler().HandleAsync(code, default);
        Assert.Equal(Errors.LinkNotFound, result.Error);
    }

    [Fact]
    public async Task Los_codigos_distinguen_mayusculas()
    {
        _repo.Items["AbC1234"] = ShortUrl.Create("AbC1234", "https://example.com", _time.Now.UtcDateTime, null, false);

        var result = await CreateHandler().HandleAsync("abc1234", default);

        Assert.Equal(Errors.LinkNotFound, result.Error);
    }
}
