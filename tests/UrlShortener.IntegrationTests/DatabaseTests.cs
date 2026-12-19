using System.Net;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using UrlShortener.Domain.ShortUrls;
using UrlShortener.Infrastructure.Persistence;

namespace UrlShortener.IntegrationTests;

/// <summary>Casos que necesitan su propia base, porque dependen de que esté vacía o en un estado anterior.</summary>
[Collection(ApiCollection.Name)]
public class DatabaseTests(ApiFixture fixture)
{
    [Fact]
    public async Task Solo_la_primera_clave_se_queda_con_los_links_sin_propietario()
    {
        await using var api = fixture.CreateApi("PrimeraClave");
        await AddOrphanLinksAsync(api, "viejo1", "viejo2");

        // A la vez, para comprobar que dos claves no se crean ambas como la primera
        var keys = await Task.WhenAll(api.CreateKeyAsync("a"), api.CreateKeyAsync("b"));
        Assert.Equal(new[] { 0, 2 }, keys.Select(k => k.ClaimedLinks).Order());

        await AddOrphanLinksAsync(api, "viejo3");
        Assert.Equal(0, (await api.CreateKeyAsync("c")).ClaimedLinks);
    }

    private static Task AddOrphanLinksAsync(ApiFactory api, params string[] codes) => api.WithDbAsync(async db =>
    {
        db.ShortUrls.AddRange(codes.Select(c => ShortUrl.Create(c, "https://example.com/", DateTime.UtcNow, null, true)));
        await db.SaveChangesAsync();
    });

    [Fact]
    public async Task Base_creada_con_EnsureCreated_se_actualiza_tras_el_script_y_conserva_sus_links()
    {
        const string database = "Anterior";
        await CreatePreMigrationsDatabaseAsync(database);

        // Sin el script el API no arranca, porque las tablas ya existen
        await using (var withoutBaseline = fixture.CreateApi(database))
        {
            var error = Assert.Throws<SqlException>(() => withoutBaseline.CreateApiClient());
            Assert.Equal(2714, error.Number);
        }

        var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "baseline-migrations.sql"));
        await using (var db = CreateDbContext(database))
        {
            await db.Database.ExecuteSqlRawAsync(script);
            await db.Database.ExecuteSqlRawAsync(script); // repetirlo no debe hacer daño
        }

        await using var api = fixture.CreateApi(database);
        Assert.Equal(HttpStatusCode.Redirect, (await api.CreateApiClient().GetAsync("/anterior1")).StatusCode);
        await api.WithDbAsync(async db => Assert.Empty(await db.Database.GetPendingMigrationsAsync()));
    }

    /// <summary>Deja la base como estaba antes de usar migraciones: el esquema inicial, sin historial.</summary>
    private async Task CreatePreMigrationsDatabaseAsync(string database)
    {
        await using var db = CreateDbContext(database);
        await db.GetService<IMigrator>().MigrateAsync("InitialCreate");
        await db.Database.ExecuteSqlRawAsync("""
            DROP TABLE [__EFMigrationsHistory];
            INSERT INTO [ShortUrls] ([Code], [LongUrl], [CreatedAtUtc], [IsCustomAlias])
            VALUES ('anterior1', 'https://example.com/', SYSUTCDATETIME(), 1);
            """);
    }

    private AppDbContext CreateDbContext(string database) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fixture.SqlConnection(database)).Options);
}
