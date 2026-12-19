using Microsoft.EntityFrameworkCore;
using UrlShortener.Application.Abstractions;
using UrlShortener.Domain.ShortUrls;

namespace UrlShortener.Infrastructure.Persistence;

internal sealed class ShortUrlRepository(AppDbContext db) : IShortUrlRepository
{
    public Task<ShortUrl?> GetByCodeAsync(string code, CancellationToken ct) =>
        db.ShortUrls.AsNoTracking().FirstOrDefaultAsync(x => x.Code == code, ct);

    public async Task<bool> TryAddAsync(ShortUrl shortUrl, CancellationToken ct)
    {
        db.ShortUrls.Add(shortUrl);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // Dejamos el contexto limpio para que el reintento no arrastre la entidad fallida
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
