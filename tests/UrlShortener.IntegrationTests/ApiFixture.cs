using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;
using Testcontainers.Redis;
using UrlShortener.Application.ApiKeys;
using UrlShortener.Infrastructure.Persistence;

namespace UrlShortener.IntegrationTests;

/// <summary>
/// Un SQL Server y un Redis reales para todas las pruebas, porque arrancarlos es lo más lento.
/// Las pruebas comparten <see cref="Api"/> y se aíslan usando códigos y claves propios; las que
/// necesitan una base vacía crean la suya con <see cref="CreateApi"/>.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    // Las mismas imágenes que docker-compose.yml
    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine").Build();

    public ApiFactory Api { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_sql.StartAsync(), _redis.StartAsync());
        Api = CreateApi("Compartida");
    }

    public ApiFactory CreateApi(string database, string? redis = null) =>
        new(SqlConnection(database), redis ?? _redis.GetConnectionString());

    public string SqlConnection(string database) =>
        new SqlConnectionStringBuilder(_sql.GetConnectionString()) { InitialCatalog = database }.ConnectionString;

    public async Task DisposeAsync()
    {
        if (Api is not null)
            await Api.DisposeAsync();

        await Task.WhenAll(_sql.DisposeAsync().AsTask(), _redis.DisposeAsync().AsTask());
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}

/// <summary>El API completo, con su Program.cs real, sobre la base y el Redis indicados.</summary>
public sealed class ApiFactory(string sqlConnection, string redisConnection) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // UseSetting y no ConfigureAppConfiguration: Program.cs lee las cadenas de conexión antes de Build()
        builder.UseSetting("ConnectionStrings:SqlServer", sqlConnection);
        builder.UseSetting("ConnectionStrings:Redis", redisConnection);
        builder.UseSetting("Shortener:CodeMultiplier", "2176477521739");
        builder.UseSetting("Shortener:CodeOffset", "1234567890123");
    }

    public HttpClient CreateApiClient(string? apiKey = null)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        if (apiKey is not null)
            client.DefaultRequestHeaders.Add("X-Api-Key", apiKey);
        return client;
    }

    /// <summary>Crea una clave con nombre único, igual que el comando "api-keys create".</summary>
    public async Task<CreateApiKeyResult> CreateKeyAsync(string? name = null)
    {
        await using var scope = Services.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<CreateApiKeyHandler>();
        return (await handler.HandleAsync(name ?? Guid.NewGuid().ToString(), default)).Value;
    }

    public async Task<HttpClient> CreateClientWithNewKeyAsync() => CreateApiClient((await CreateKeyAsync()).Key);

    public async Task WithDbAsync(Func<AppDbContext, Task> action)
    {
        await using var scope = Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}
