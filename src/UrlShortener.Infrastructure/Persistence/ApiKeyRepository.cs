using System.Data;
using Microsoft.EntityFrameworkCore;
using UrlShortener.Application.Abstractions;
using UrlShortener.Domain.ApiKeys;

namespace UrlShortener.Infrastructure.Persistence;

internal sealed class ApiKeyRepository(AppDbContext db) : IApiKeyRepository
{
    public Task<long?> FindActiveIdAsync(byte[] keyHash, CancellationToken ct) =>
        db.ApiKeys
            .Where(x => x.KeyHash == keyHash && x.RevokedAtUtc == null)
            .Select(x => (long?)x.Id)
            .FirstOrDefaultAsync(ct);

    public async Task<int?> TryAddAsync(string name, byte[] keyHash, DateTime createdAtUtc, CancellationToken ct)
    {
        try
        {
            // Con reintentos automáticos, EF exige que la transacción completa vaya dentro de la estrategia
            return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                db.ChangeTracker.Clear();

                // Serializable: dos claves creadas a la vez no pueden creerse ambas la primera
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

                var isFirst = !await db.ApiKeys.AnyAsync(ct);
                var key = ApiKey.Create(name, keyHash, createdAtUtc);
                db.ApiKeys.Add(key);
                await db.SaveChangesAsync(ct);

                // Los links anteriores a las API keys no tienen dueño: se los queda la primera clave
                var claimed = isFirst
                    ? await db.ShortUrls
                        .Where(x => x.ApiKeyId == null)
                        .ExecuteUpdateAsync(s => s.SetProperty(x => x.ApiKeyId, key.Id), ct)
                    : 0;

                await tx.CommitAsync(ct);
                return claimed;
            });
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            db.ChangeTracker.Clear();
            return null;
        }
    }

    public async Task<bool> TryRevokeAsync(string name, DateTime revokedAtUtc, CancellationToken ct) =>
        await db.ApiKeys
            .Where(x => x.Name == name && x.RevokedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAtUtc, revokedAtUtc), ct) > 0;
}
