using Microsoft.EntityFrameworkCore;
using UrlShortener.Application.Abstractions;
using UrlShortener.Application.Common;
using UrlShortener.Domain.Clicks;

namespace UrlShortener.Infrastructure.Persistence;

internal sealed class ClickRepository(AppDbContext db) : IClickRepository
{
    public async Task AddRangeAsync(IReadOnlyCollection<ClickEvent> clicks, CancellationToken ct)
    {
        db.Clicks.AddRange(clicks);
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
    }

    public async Task<ClickSummary> GetSummaryAsync(string code, DateTime fromUtc, TimeZoneInfo timeZone, int topReferrers, CancellationToken ct)
    {
        var byCode = db.Clicks.AsNoTracking().Where(c => c.Code == code);

        var total = await byCode.LongCountAsync(ct);
        var lastClick = await byCode.MaxAsync(c => (DateTime?)c.ClickedAtUtc, ct);

        var inRange = byCode.Where(c => c.ClickedAtUtc >= fromUtc);

        // SQL agrupa por cuartos de hora y aquí se juntan en días locales: todos los desfases actuales son
        // múltiplos de 15 minutos. Así no dependemos de las zonas de SQL Server, que usa nombres de Windows.
        var quarters = await inRange
            .GroupBy(c => new { c.ClickedAtUtc.Date, c.ClickedAtUtc.Hour, Quarter = c.ClickedAtUtc.Minute / 15 })
            .Select(g => new { g.Key.Date, g.Key.Hour, g.Key.Quarter, Clicks = g.Count() })
            .ToListAsync(ct);

        var daily = quarters
            .GroupBy(q => timeZone.LocalDate(q.Date.AddHours(q.Hour).AddMinutes(q.Quarter * 15)))
            .Select(g => (g.Key, g.Sum(q => q.Clicks)))
            .ToList();

        var referrers = await inRange
            .GroupBy(c => c.RefererHost)
            .Select(g => new { Host = g.Key, Clicks = g.Count() })
            .OrderByDescending(x => x.Clicks)
            .Take(topReferrers)
            .ToListAsync(ct);

        return new ClickSummary(
            total,
            lastClick,
            daily,
            referrers.Select(r => (r.Host, r.Clicks)).ToList());
    }
}
