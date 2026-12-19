using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using UrlShortener.Application.Abstractions;
using UrlShortener.Infrastructure.Caching;
using UrlShortener.Infrastructure.Clicks;
using UrlShortener.Infrastructure.Ids;
using UrlShortener.Infrastructure.Persistence;

namespace UrlShortener.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var sqlConnection = configuration.GetConnectionString("SqlServer")
            ?? throw new InvalidOperationException("Falta ConnectionStrings:SqlServer");

        var redisConnection = configuration.GetConnectionString("Redis")
            ?? throw new InvalidOperationException("Falta ConnectionStrings:Redis");

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlServer(sqlConnection, sql => sql.EnableRetryOnFailure(maxRetryCount: 3)));

        services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = redisConnection;
            options.InstanceName = "shortener:";
        });

        services.AddScoped<IShortUrlRepository, ShortUrlRepository>();
        services.AddSingleton<IIdGenerator, SqlSequenceIdGenerator>();
        services.AddSingleton<IShortUrlCache, RedisShortUrlCache>();

        // Clics: la misma instancia hace de cola (para el handler) y de fuente (para el worker)
        services.AddSingleton<ChannelClickQueue>();
        services.AddSingleton<IClickQueue>(sp => sp.GetRequiredService<ChannelClickQueue>());
        services.AddScoped<IClickRepository, ClickRepository>();
        services.AddHostedService<ClickFlushService>();

        return services;
    }

    /// <summary>
    /// Crea la base y el esquema si no existen. Reintenta porque el contenedor de SQL Server
    /// tarda unos segundos en aceptar conexiones. Para producción, cambiar a migraciones.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseInitializer");

        const int maxAttempts = 10;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await db.Database.EnsureCreatedAsync(ct);
                logger.LogInformation("Base de datos lista");
                return;
            }
            catch (Exception ex) when (attempt < maxAttempts)
            {
                logger.LogWarning(ex, "SQL Server aún no responde (intento {Attempt}/{Max})", attempt, maxAttempts);
                await Task.Delay(TimeSpan.FromSeconds(3), ct);
            }
        }
    }
}
