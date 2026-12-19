using UrlShortener.Application.ApiKeys;
using UrlShortener.Application.Common;

namespace UrlShortener.UnitTests.Application;

public class ApiKeyTests
{
    private readonly InMemoryApiKeyRepository _repo = new();
    private readonly FixedTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));

    private Task<Result<CreateApiKeyResult>> CreateAsync(string? name) =>
        new CreateApiKeyHandler(_repo, _time).HandleAsync(name, default);

    private Task<long?> AuthenticateAsync(string? key) =>
        new AuthenticateApiKeyHandler(_repo).HandleAsync(key, default);

    [Fact]
    public async Task La_clave_creada_autentica_y_solo_se_guarda_su_hash()
    {
        var key = (await CreateAsync("web")).Value.Key;

        Assert.True(ApiKeyToken.IsWellFormed(key));
        Assert.Equal(ApiKeyToken.Hash(key), Assert.Single(_repo.Hashes));
        Assert.Equal(1, await AuthenticateAsync(key));
    }

    [Fact]
    public async Task Cada_clave_es_distinta()
    {
        var a = (await CreateAsync("a")).Value.Key;
        var b = (await CreateAsync("b")).Value.Key;

        Assert.NotEqual(a, b);
        Assert.NotEqual(await AuthenticateAsync(a), await AuthenticateAsync(b));
    }

    [Fact]
    public async Task Clave_revocada_deja_de_autenticar()
    {
        var key = (await CreateAsync("web")).Value.Key;
        var revoke = new RevokeApiKeyHandler(_repo, _time);

        Assert.True((await revoke.HandleAsync("web", default)).IsSuccess);

        Assert.Null(await AuthenticateAsync(key));
        Assert.Equal(Errors.ApiKeyNotFound, (await revoke.HandleAsync("web", default)).Error);
    }

    [Fact]
    public async Task Nombre_repetido_devuelve_conflicto()
    {
        await CreateAsync("web");
        Assert.Equal(Errors.ApiKeyNameTaken, (await CreateAsync(" web ")).Error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task Nombre_vacio_se_rechaza(string? name) =>
        Assert.Equal(Errors.ApiKeyNameInvalid, (await CreateAsync(name)).Error);

    [Fact]
    public async Task Nombre_muy_largo_se_rechaza() =>
        Assert.Equal(Errors.ApiKeyNameInvalid, (await CreateAsync(new string('a', 101))).Error);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("usk_corta")]
    public async Task Clave_mal_formada_no_llega_a_la_base(string? key)
    {
        Assert.Null(await AuthenticateAsync(key));
        Assert.Equal(0, _repo.Lookups);
    }

    [Fact]
    public async Task Clave_desconocida_no_autentica() =>
        Assert.Null(await AuthenticateAsync(ApiKeyToken.Generate()));
}
