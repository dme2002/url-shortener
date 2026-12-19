using UrlShortener.Application.Common;
using UrlShortener.Application.Validation;

namespace UrlShortener.UnitTests.Application;

public class UrlRulesTests
{
    private static readonly ShortenerOptions Options = new()
    {
        BaseUrl = "https://sho.rt",
        BlockedHosts = ["malo.com"]
    };

    [Theory]
    [InlineData("https://www.unah.edu.hn")]
    [InlineData("http://example.com/path?q=1#frag")]
    public void Acepta_urls_http_y_https(string url) =>
        Assert.Null(UrlRules.ValidateLongUrl(url, Options));

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    [InlineData("ftp://example.com/file")]
    [InlineData("file:///etc/passwd")]
    [InlineData("/ruta/relativa")]
    [InlineData("no es una url")]
    public void Rechaza_esquemas_peligrosos_o_urls_invalidas(string url) =>
        Assert.Equal(Errors.UrlInvalid, UrlRules.ValidateLongUrl(url, Options));

    [Fact]
    public void Rechaza_url_vacia() =>
        Assert.Equal(Errors.UrlRequired, UrlRules.ValidateLongUrl("  ", Options));

    [Fact]
    public void Rechaza_urls_del_propio_dominio() =>
        Assert.Equal(Errors.UrlSelfReference, UrlRules.ValidateLongUrl("https://sho.rt/abc1234", Options));

    [Theory]
    [InlineData("https://malo.com")]
    [InlineData("https://sub.malo.com/x")]
    public void Rechaza_dominios_bloqueados_y_subdominios(string url) =>
        Assert.Equal(Errors.UrlBlocked, UrlRules.ValidateLongUrl(url, Options));

    [Fact]
    public void No_bloquea_dominios_que_solo_terminan_parecido() =>
        Assert.Null(UrlRules.ValidateLongUrl("https://nomalo.com", Options));

    [Theory]
    [InlineData("promo-2027")]
    [InlineData("mi_link")]
    [InlineData("abc")]
    public void Acepta_alias_validos(string alias) =>
        Assert.Null(UrlRules.ValidateAlias(alias));

    [Theory]
    [InlineData("ab")]
    [InlineData("con espacio")]
    [InlineData("acentuación")]
    [InlineData("../admin")]
    public void Rechaza_alias_mal_formados(string alias) =>
        Assert.Equal(Errors.AliasInvalid, UrlRules.ValidateAlias(alias));

    [Theory]
    [InlineData("api")]
    [InlineData("HEALTH")]
    public void Rechaza_alias_reservados(string alias) =>
        Assert.Equal(Errors.AliasReserved, UrlRules.ValidateAlias(alias));
}
