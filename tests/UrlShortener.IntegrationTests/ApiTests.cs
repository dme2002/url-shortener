using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UrlShortener.Application.ApiKeys;
using UrlShortener.Application.Common;
using UrlShortener.Application.ShortUrls;
using UrlShortener.Domain.Clicks;
using UrlShortener.Domain.ShortUrls;

namespace UrlShortener.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ApiTests(ApiFixture fixture)
{
    private readonly ApiFactory _api = fixture.Api;

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string? alias = null, string longUrl = "https://example.com/") =>
        client.PostAsJsonAsync("/api/v1/urls", new { longUrl, alias });

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string title)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(title, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
    }

    [Fact]
    public async Task Crear_redirigir_y_ver_estadisticas()
    {
        var owner = await _api.CreateClientWithNewKeyAsync();
        var visitor = _api.CreateApiClient();

        var created = await PostAsync(owner);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var code = (await created.Content.ReadFromJsonAsync<CreateShortUrlResult>())!.Code;

        var fromFacebook = new HttpRequestMessage(HttpMethod.Get, $"/{code}");
        fromFacebook.Headers.Referrer = new Uri("https://www.facebook.com/post?id=1");
        var redirect = await visitor.SendAsync(fromFacebook);
        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        Assert.Equal("https://example.com/", redirect.Headers.Location!.ToString());
        await visitor.GetAsync($"/{code}");

        var stats = await WaitForClicksAsync(owner, code, 2);

        Assert.Equal(2, stats.TotalClicks);
        Assert.Equal(2, stats.Daily.Sum(d => d.Clicks));
        Assert.Equal(DateTimeKind.Utc, stats.LastClickAtUtc!.Value.Kind);
        Assert.Contains(new ReferrerClicks("www.facebook.com", 1), stats.TopReferrers);
        Assert.Contains(new ReferrerClicks("(directo)", 1), stats.TopReferrers);
    }

    /// <summary>Los clics se guardan en segundo plano cada 2 segundos, así que hay que esperarlos.</summary>
    private static async Task<ShortUrlStats> WaitForClicksAsync(HttpClient owner, string code, long expected)
    {
        ShortUrlStats stats = null!;
        for (var attempt = 0; attempt < 30; attempt++)
        {
            stats = (await owner.GetFromJsonAsync<ShortUrlStats>($"/api/v1/urls/{code}/stats?days=2"))!;
            if (stats.TotalClicks >= expected)
                break;
            await Task.Delay(500);
        }
        return stats;
    }

    [Theory]
    [InlineData("America/Tegucigalpa", "zona1")]
    [InlineData("Asia/Kathmandu", "zona2")] // UTC+5:45
    public async Task Los_clics_por_dia_respetan_la_zona_horaria(string zoneName, string code)
    {
        var owner = await _api.CreateClientWithNewKeyAsync();
        await PostAsync(owner, code);

        // Un clic un minuto antes de la medianoche local y dos desde la medianoche
        var zone = TimeZones.Find(zoneName)!;
        var today = zone.LocalDate(DateTime.UtcNow);
        var midnight = zone.StartOfDayUtc(today);
        await _api.WithDbAsync(async db =>
        {
            db.Clicks.AddRange(
                ClickEvent.Create(code, midnight.AddMinutes(-1), null, null),
                ClickEvent.Create(code, midnight, null, null),
                ClickEvent.Create(code, midnight.AddHours(3), null, null));
            await db.SaveChangesAsync();
        });

        var stats = (await owner.GetFromJsonAsync<ShortUrlStats>($"/api/v1/urls/{code}/stats?days=2&timeZone={zoneName}"))!;

        Assert.Equal(new[] { new DailyClicks(today.AddDays(-1), 1), new DailyClicks(today, 2) }, stats.Daily);
    }

    [Fact]
    public async Task Zona_horaria_desconocida_responde_400()
    {
        var client = await _api.CreateClientWithNewKeyAsync();
        await PostAsync(client, "zonamala");

        await AssertProblemAsync(
            await client.GetAsync("/api/v1/urls/zonamala/stats?timeZone=Marte/Olimpo"), HttpStatusCode.BadRequest, "time_zone.invalid");
    }

    [Fact]
    public async Task Sin_clave_valida_responde_401()
    {
        foreach (var client in new[] { _api.CreateApiClient(), _api.CreateApiClient(ApiKeyToken.Generate()) })
        {
            await AssertProblemAsync(await PostAsync(client), HttpStatusCode.Unauthorized, "api_key.unauthorized");
            await AssertProblemAsync(await client.GetAsync("/api/v1/urls/abc1234/stats"), HttpStatusCode.Unauthorized, "api_key.unauthorized");
        }
    }

    [Fact]
    public async Task Clave_revocada_responde_401_pero_sus_links_siguen_redirigiendo()
    {
        var key = await _api.CreateKeyAsync();
        var client = _api.CreateApiClient(key.Key);
        await PostAsync(client, "revocado1");

        await using (var scope = _api.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<RevokeApiKeyHandler>().HandleAsync(key.Name, default);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/urls/revocado1/stats")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await _api.CreateApiClient().GetAsync("/revocado1")).StatusCode);
    }

    [Fact]
    public async Task Las_estadisticas_de_otra_clave_responden_404()
    {
        var owner = await _api.CreateClientWithNewKeyAsync();
        var other = await _api.CreateClientWithNewKeyAsync();
        await PostAsync(owner, "ajeno1");

        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/api/v1/urls/ajeno1/stats")).StatusCode);
        await AssertProblemAsync(await other.GetAsync("/api/v1/urls/ajeno1/stats"), HttpStatusCode.NotFound, "link.not_found");
    }

    [Fact]
    public async Task Alias_repetido_responde_409()
    {
        var client = await _api.CreateClientWithNewKeyAsync();
        await PostAsync(client, "repetido1");

        await AssertProblemAsync(await PostAsync(client, "repetido1"), HttpStatusCode.Conflict, "alias.taken");
    }

    [Fact]
    public async Task Los_codigos_distinguen_mayusculas_en_sql_server()
    {
        var client = await _api.CreateClientWithNewKeyAsync();
        Assert.Equal(HttpStatusCode.Created, (await PostAsync(client, "CASO1", "https://mayus.com/")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await PostAsync(client, "caso1", "https://minus.com/")).StatusCode);

        await _api.WithDbAsync(async db =>
        {
            // Sin tracking, como el repositorio: al rastrear, EF trata "CASO1" y "caso1" como la misma clave
            var links = db.ShortUrls.AsNoTracking();
            Assert.Equal("https://mayus.com/", (await links.SingleAsync(x => x.Code == "CASO1")).LongUrl);
            Assert.Equal("https://minus.com/", (await links.SingleAsync(x => x.Code == "caso1")).LongUrl);
        });
    }

    [Fact]
    public async Task Link_expirado_responde_410_y_el_inexistente_404()
    {
        var created = DateTime.UtcNow.AddDays(-2);
        await _api.WithDbAsync(async db =>
        {
            db.ShortUrls.Add(ShortUrl.Create("vencido1", "https://example.com/", created, created.AddDays(1), true));
            await db.SaveChangesAsync();
        });
        var visitor = _api.CreateApiClient();

        await AssertProblemAsync(await visitor.GetAsync("/vencido1"), HttpStatusCode.Gone, "link.expired");
        await AssertProblemAsync(await visitor.GetAsync("/noexiste"), HttpStatusCode.NotFound, "link.not_found");
    }

    [Fact]
    public async Task La_redireccion_sale_de_redis_sin_ir_a_la_base()
    {
        await PostAsync(await _api.CreateClientWithNewKeyAsync(), "encache1");
        await _api.WithDbAsync(db => db.ShortUrls.Where(x => x.Code == "encache1").ExecuteDeleteAsync());

        // Ya no está en SQL: solo puede responder desde la caché
        Assert.Equal(HttpStatusCode.Redirect, (await _api.CreateApiClient().GetAsync("/encache1")).StatusCode);
    }

    [Fact]
    public async Task Con_redis_caido_se_sigue_creando_y_redirigiendo()
    {
        const string deadRedis = "127.0.0.1:1,abortConnect=false,connectTimeout=300,syncTimeout=300,asyncTimeout=300";
        await using var api = fixture.CreateApi("SinRedis", deadRedis);

        Assert.Equal(HttpStatusCode.Created, (await PostAsync(await api.CreateClientWithNewKeyAsync(), "sinredis1")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await api.CreateApiClient().GetAsync("/sinredis1")).StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("62")]
    public async Task Sin_parametros_de_codigos_validos_el_api_no_arranca(string multiplier)
    {
        await using var api = _api.WithWebHostBuilder(b => b.UseSetting("Shortener:CodeMultiplier", multiplier));

        Assert.Throws<OptionsValidationException>(() => api.CreateClient());
    }

    [Fact]
    public async Task El_limite_de_creacion_es_por_clave()
    {
        var client = await _api.CreateClientWithNewKeyAsync();
        var other = await _api.CreateClientWithNewKeyAsync();

        // La ventana es de un minuto: si justo se reinicia a mitad, con 41 intentos igual se excede en una de las dos
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 41; i++)
            statuses.Add((await PostAsync(client)).StatusCode);

        Assert.All(statuses.Take(20), s => Assert.Equal(HttpStatusCode.Created, s));
        Assert.Contains(HttpStatusCode.TooManyRequests, statuses);
        Assert.Equal(HttpStatusCode.Created, (await PostAsync(other)).StatusCode);
    }
}
