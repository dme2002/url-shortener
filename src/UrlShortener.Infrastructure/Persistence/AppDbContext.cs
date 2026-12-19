using Microsoft.EntityFrameworkCore;
using UrlShortener.Domain.ApiKeys;
using UrlShortener.Domain.Clicks;
using UrlShortener.Domain.ShortUrls;
using UrlShortener.Infrastructure.Ids;

namespace UrlShortener.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public const string IdBlockSequence = "IdBlockSequence";

    public DbSet<ShortUrl> ShortUrls => Set<ShortUrl>();
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();
    public DbSet<ClickEvent> Clicks => Set<ClickEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Cada NEXT VALUE FOR entrega el inicio de un bloque de 1000 IDs
        modelBuilder.HasSequence<long>(IdBlockSequence)
            .StartsAt(1)
            .IncrementsBy(SqlSequenceIdGenerator.BlockSize);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
