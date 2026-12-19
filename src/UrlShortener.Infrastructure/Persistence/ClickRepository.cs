using Microsoft.EntityFrameworkCore;
using UrlShortener.Application.Abstractions;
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

    public async Task<ClickSummary> GetSummaryAsync(string code, DateTime fromUtc, int topReferrers, CancellationToken ct)
    {
        var byCode = db.Clicks.AsNoTracking().Where(c => c.Code == code);

        var total = await byCode.LongCountAsync(ct);
        var lastClick = await byCode.MaxAsync(c => (DateTime?)c.ClickedAtUtc, ct);

        var inRange = byCode.Where(c => c.ClickedAtUtc >= fromUtc);

        var daily = await inRange
            .GroupBy(c => c.ClickedAtUtc.Date)
            .Select(g => new { Day = g.Key, Clicks = g.Count() })
            .ToListAsync(ct);

        var referrers = await inRange
            .GroupBy(c => c.RefererHost)
            .Select(g => new { Host = g.Key, Clicks = g.Count() })
            .OrderByDescending(x => x.Clicks)
            .Take(topReferrers)
            .ToListAsync(ct);

        return new ClickSummary(
            total,
            lastClick,
            daily.Select(d => (DateOnly.FromDateTime(d.Day), d.Clicks)).ToList(),
            referrers.Select(r => (r.Host, r.Clicks)).ToList());
    }
}
